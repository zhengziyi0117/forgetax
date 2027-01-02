using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.Multiplayer
{
    /// <summary>
    /// A real, physically walkable 3D copy of a connected teammate's ForgeTax workshop on Blacksmith Street.
    /// Driven by its own isolated ForgeEngine fed from the teammate's live workshop_snapshot.
    /// Visitors can physically walk in through its swinging North Wall arched door, inspect its relics &amp; boards,
    /// steal swords directly off its 3D rack/floor/anvil/altar, or drop carried swords onto its floor.
    /// </summary>
    public sealed class RemoteWorkshopInstance : MonoBehaviour
    {
        private static readonly string[] CloneRootNames =
        {
            "WorkshopRoom",
            "Station0_AnvilAndProbBoard",
            "Station1_Furnace",
            "Station2_DragonAltarAndBell",
            "Station3_VendingAndGhost",
            "Station_SwordRack",
            "Station_StarterRelicTable"
        };

        public string OwnerPlayerId { get; private set; } = "";
        public string OwnerNickname { get; private set; } = "队友";
        public int Slot { get; private set; }
        public ForgeEngine Engine { get; private set; }
        public SwordCarryLocation SwordLocation { get; private set; } = SwordCarryLocation.OnSwordRack;
        public WorkshopDoorController DoorController { get; private set; }
        public SwordRackStation RackStation { get; private set; }

        private AnvilSwordVisual _anvilSword;
        private DragonAltarStation _dragonAltar;
        private DiegeticWallProbBoard _probBoard;
        private DiegeticCalendarBoard _calendarBoard;
        private VendingMachineStation _vendingStation;
        private StarterRelicTableStation _starterTable;
        private Transform _floorRoot;
        private readonly HashSet<int> _floorSwordIds = new HashSet<int>();
        private readonly List<GameObject> _floorSwordObjects = new List<GameObject>();
        private bool _built;

        public void Build(Vector3 relativePos, float relativeYawDeg, string ownerPlayerId, string ownerNickname, int slot, int day, bool bellReady, bool doorOpen)
        {
            OwnerPlayerId = ownerPlayerId ?? "";
            OwnerNickname = string.IsNullOrEmpty(ownerNickname) ? "队友" : ownerNickname;
            Slot = slot;

            transform.localPosition = relativePos;
            transform.localRotation = Quaternion.Euler(0f, relativeYawDeg, 0f);
            transform.localScale = Vector3.one;

            Engine = new ForgeEngine();
            Engine.LocalBlacksmithName = OwnerNickname;
            Engine.StartNewRun();

            if (!_built)
            {
                _built = true;
                CloneWorkshopVisuals();
            }

            if (DoorController != null)
            {
                DoorController.SetPortalActive(true);
                DoorController.SetOwnerInfo(OwnerPlayerId, OwnerNickname, day, bellReady);
                DoorController.SetOpen(doorOpen, immediate: true);
            }
            TagAllInteractables();
            RefreshStations();
        }

        public void UpdateMeta(string nickname, int slot, int day, bool bellReady, bool doorOpen, Vector3 relativePos, float relativeYawDeg)
        {
            if (!string.IsNullOrEmpty(nickname)) OwnerNickname = nickname;
            Slot = slot;
            transform.localPosition = relativePos;
            transform.localRotation = Quaternion.Euler(0f, relativeYawDeg, 0f);
            if (DoorController != null)
            {
                DoorController.SetOwnerInfo(OwnerPlayerId, OwnerNickname, day, bellReady);
                DoorController.SetOpen(doorOpen, immediate: false);
            }
        }

        public void SetDoorOpen(bool open)
        {
            if (DoorController != null) DoorController.SetOpen(open, immediate: false);
        }

        public bool ApplySnapshot(string snapshotJson)
        {
            if (string.IsNullOrEmpty(snapshotJson) || Engine == null) return false;
            CoopWorldSnapshot snap;
            try { snap = JsonUtility.FromJson<CoopWorldSnapshot>(snapshotJson); }
            catch { return false; }
            if (snap == null || string.IsNullOrEmpty(snap.engineJson)) return false;

            if (!Engine.LoadFromJson(snap.engineJson)) return false;
            if (snap.selectedSwordId > 0 && Engine.State != null)
            {
                Engine.SelectSword(snap.selectedSwordId);
            }
            SwordLocation = Enum.IsDefined(typeof(SwordCarryLocation), snap.swordLocation)
                ? (SwordCarryLocation)snap.swordLocation
                : SwordCarryLocation.OnSwordRack;

            RebuildFloorSwords(snap.floorSwordsData);
            RefreshStations();
            TagAllInteractables();
            return true;
        }

        public bool IsSwordOnFloor(int swordId) => _floorSwordIds.Contains(swordId);

        public int ResolveStealableSwordId(WorkshopInteractable wi)
        {
            if (wi == null || Engine == null || Engine.State == null || Engine.State.Swords == null) return -1;
            switch (wi.kind)
            {
                case InteractableKind.FloorSword:
                    return wi.swordId;
                case InteractableKind.SwordRack:
                {
                    int id = RackStation != null ? RackStation.GetSwordIdAtSlot(wi.slotIndex) : -1;
                    if (id >= 0) return id;
                    for (int i = 0; i < Engine.State.Swords.Count; i++)
                    {
                        Sword s = Engine.State.Swords[i];
                        if (s == null || s.OnAltar || _floorSwordIds.Contains(s.Id)) continue;
                        if (SwordLocation == SwordCarryLocation.OnAnvil && Engine.State.SelectedSwordId == s.Id) continue;
                        if (SwordLocation == SwordCarryLocation.InPlayerHand && Engine.State.SelectedSwordId == s.Id) continue;
                        return s.Id;
                    }
                    return -1;
                }
                case InteractableKind.Anvil:
                {
                    if (SwordLocation != SwordCarryLocation.OnAnvil) return -1;
                    Sword sw = Engine.GetSelectedSword();
                    return (sw != null && !sw.OnAltar) ? sw.Id : -1;
                }
                case InteractableKind.DragonAltar:
                {
                    Sword sw = Engine.State.Swords.Find(s => s != null && s.OnAltar);
                    return sw != null ? sw.Id : -1;
                }
                default:
                    return -1;
            }
        }

        /// <summary>
        /// Returns true if worldPos is physically inside this remote workshop's interior footprint,
        /// outputting room-local coordinates (for gifting/dropping a sword onto this teammate's floor).
        /// </summary>
        public bool TryGetLocalRoomPosIfInside(Vector3 worldPos, out Vector3 localPos)
        {
            localPos = transform.InverseTransformPoint(worldPos);
            return localPos.x >= -3.9f && localPos.x <= 3.9f && localPos.z >= -3.9f && localPos.z <= 3.9f;
        }

        private void CloneWorkshopVisuals()
        {
            for (int i = 0; i < CloneRootNames.Length; i++)
            {
                GameObject src = FindSceneRoot(CloneRootNames[i]);
                if (src == null) continue;
                GameObject copy = Instantiate(src, transform, false);
                copy.name = CloneRootNames[i];
                copy.transform.localPosition = src.transform.position;
                copy.transform.localRotation = src.transform.rotation;
                copy.transform.localScale = src.transform.localScale;
            }

            // Strip any AudioSource/AudioListener/Camera and keep URP per-room light budget lean (main fill + dragon eye)
            foreach (AudioListener al in GetComponentsInChildren<AudioListener>(true)) Destroy(al);
            foreach (Camera cam in GetComponentsInChildren<Camera>(true)) Destroy(cam);
            foreach (AudioSource src in GetComponentsInChildren<AudioSource>(true)) src.enabled = false;
            foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            foreach (Light l in GetComponentsInChildren<Light>(true))
            {
                bool keep = l.gameObject.name.Contains("Workshop_MainFillLight") || l.gameObject.name.Contains("DragonEye_RedLight");
                if (!keep)
                {
                    l.enabled = false;
                }
                else
                {
                    l.shadows = LightShadows.None;
                    l.intensity *= 0.85f;
                }
            }

            RackStation = GetComponentInChildren<SwordRackStation>(true);
            _anvilSword = GetComponentInChildren<AnvilSwordVisual>(true);
            _dragonAltar = GetComponentInChildren<DragonAltarStation>(true);
            _probBoard = GetComponentInChildren<DiegeticWallProbBoard>(true);
            _calendarBoard = GetComponentInChildren<DiegeticCalendarBoard>(true);
            _vendingStation = GetComponentInChildren<VendingMachineStation>(true);
            _starterTable = GetComponentInChildren<StarterRelicTableStation>(true);

            // Set up real 3D swinging door & North Wall doorway cutout on this cloned workshop
            Transform roomPlaceholder = FindDescendant("WorkshopRoom_Placeholder");
            Transform doorRoot = FindDescendant("NorthWall_ArchedDoor");
            if (doorRoot != null)
            {
                DoorController = doorRoot.GetComponent<WorkshopDoorController>();
                if (DoorController == null) DoorController = doorRoot.gameObject.AddComponent<WorkshopDoorController>();
                DoorController.Initialize(roomPlaceholder, doorRoot, OwnerPlayerId, OwnerNickname);
            }

            GameObject floorGo = new GameObject("RemoteFloorSwords");
            floorGo.transform.SetParent(transform, false);
            _floorRoot = floorGo.transform;
        }

        private void RefreshStations()
        {
            if (Engine == null || Engine.State == null) return;
            Sword sw = Engine.GetSelectedSword();

            bool swordOnAnvil = SwordLocation == SwordCarryLocation.OnAnvil && sw != null && !sw.OnAltar;
            if (_anvilSword != null)
            {
                _anvilSword.SetSwordVisible(swordOnAnvil);
                if (swordOnAnvil) _anvilSword.UpdateSwordAppearance(sw, false);
            }
            if (RackStation != null)
            {
                RackStation.RefreshRackSwords(Engine, SwordLocation, _floorSwordIds);
            }
            if (_probBoard != null) _probBoard.Refresh(Engine);
            if (_calendarBoard != null) _calendarBoard.Refresh(Engine);
            if (_dragonAltar != null) _dragonAltar.Refresh(Engine);
            if (_vendingStation != null) _vendingStation.Refresh(Engine);
            if (_starterTable != null) _starterTable.Refresh(Engine);
        }

        private void RebuildFloorSwords(string floorSwordsData)
        {
            for (int i = 0; i < _floorSwordObjects.Count; i++)
            {
                if (_floorSwordObjects[i] != null) Destroy(_floorSwordObjects[i]);
            }
            _floorSwordObjects.Clear();
            _floorSwordIds.Clear();

            if (_floorRoot == null || Engine == null || Engine.State == null || string.IsNullOrEmpty(floorSwordsData)) return;

            string[] segs = floorSwordsData.Split(';');
            for (int i = 0; i < segs.Length; i++)
            {
                string seg = segs[i];
                if (string.IsNullOrEmpty(seg)) continue;
                string[] parts = seg.Split(':');
                if (parts.Length < 3) continue;
                if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)) continue;
                if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float lx)) continue;
                if (!float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float lz)) continue;

                Sword sw = Engine.State.Swords.Find(s => s != null && s.Id == id && !s.OnAltar);
                if (sw == null) continue;
                _floorSwordIds.Add(id);

                GameObject root = new GameObject($"RemoteFloorSword_{id}");
                root.transform.SetParent(_floorRoot, false);
                root.transform.localPosition = new Vector3(lx, 0.06f, lz);
                float yaw = ((id * 53) % 360);
                root.transform.localRotation = Quaternion.Euler(90f, yaw, 0f);

                string formId = SwordModelLibrary.ResolveFormId(sw);
                GameObject model = SwordModelLibrary.InstantiateSwordModel(formId, root.transform, out _);
                if (model != null)
                {
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localScale = Vector3.one * 0.72f;
                }

                BoxCollider col = root.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.42f, 0f);
                col.size = new Vector3(0.42f, 1.15f, 0.34f);

                WorkshopInteractable wi = root.AddComponent<WorkshopInteractable>();
                wi.kind = InteractableKind.FloorSword;
                wi.swordId = id;
                wi.ownerPlayerId = OwnerPlayerId;
                wi.remoteWorkshop = this;
                SwordFormDef def = sw.GetCurrentForm();
                string swName = def != null && !string.IsNullOrEmpty(def.NameZh) ? def.NameZh : "剑";
                wi.displayName = $"{OwnerNickname}的 {swName} +{sw.Level}";
                wi.actionHint = "顺走这把剑";

                _floorSwordObjects.Add(root);
            }
        }

        private void TagAllInteractables()
        {
            WorkshopInteractable[] list = GetComponentsInChildren<WorkshopInteractable>(true);
            for (int i = 0; i < list.Length; i++)
            {
                WorkshopInteractable wi = list[i];
                if (wi == null) continue;
                wi.ownerPlayerId = OwnerPlayerId;
                if (wi.kind != InteractableKind.WorkshopDoor)
                {
                    wi.remoteWorkshop = this;
                }
            }
        }

        private Transform FindDescendant(string targetName)
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == targetName) return all[i];
            }
            return null;
        }

        private static GameObject FindSceneRoot(string rootName)
        {
            GameObject[] all = FindObjectsOfType<GameObject>(true);
            for (int i = 0; i < all.Length; i++)
            {
                GameObject g = all[i];
                if (g != null && g.transform.parent == null && g.name == rootName) return g;
            }
            return GameObject.Find(rootName);
        }
    }
}
