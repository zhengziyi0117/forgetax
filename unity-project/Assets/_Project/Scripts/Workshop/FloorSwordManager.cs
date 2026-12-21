using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Audio;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Manages v23 #5: placing held swords upright on the workshop floor and picking them back up.
    /// - Keeps all floor swords strictly inside room bounds and clear of all 7 stations (>= 0.45m)
    ///   and other floor swords (>= 0.35m).
    /// - Uses controlled parabolic flight (no Rigidbody) and SwordModelLibrary shared materials (zero leaks).
    /// - Persists floor sword IDs and XZ coordinates in PlayerPrefs under "forgetax_floor_swords_v1".
    /// </summary>
    public sealed class FloorSwordManager : MonoBehaviour
    {
        public const string PrefsKey = "forgetax_floor_swords_v1";

        public const float RoomMinX = -3.2f;
        public const float RoomMaxX = 3.2f;
        public const float RoomMinZ = -2.9f;
        public const float RoomMaxZ = 2.9f;
        public const float StationClearance = 0.45f;
        public const float SwordMinSpacing = 0.35f;
        private const float FloorSwordScale = 0.85f;
        private const float TossDuration = 0.40f;

        private static readonly Vector2[] StationExclusionCenters = new Vector2[]
        {
            new Vector2(-3.72f, -1.45f), // SwordRack
            new Vector2(-3.72f,  1.35f), // StarterRelicTable
            new Vector2(-0.74f,  2.48f), // Anvil
            new Vector2(-1.68f, -3.72f), // VendingMachine
            new Vector2( 1.55f, -3.72f), // DragonAltar
            new Vector2( 3.48f,  1.85f), // Furnace
            new Vector2( 3.42f, -1.15f), // GhostMerchant
        };

        private sealed class FloorSwordEntry
        {
            public int SwordId;
            public string FormId;
            public GameObject RootObj;
            public Transform ModelHolder;
            public GameObject ModelObj;
            public Renderer[] Renderers;
            public WorkshopInteractable Interactable;
            public Vector3 LandedPos;
            public Quaternion LandedRot;
            public bool IsFlying;
            public float FlyTimer;
            public Vector3 FlyStartPos;
            public float SpinDir;
        }

        private readonly Dictionary<int, FloorSwordEntry> _entries = new Dictionary<int, FloorSwordEntry>(16);
        private readonly HashSet<int> _floorIdCache = new HashSet<int>();
        private readonly List<int> _removeBuffer = new List<int>(8);
        private MaterialPropertyBlock _mpb;
        private Transform _container;

        public int Count => _entries.Count;
        public ICollection<int> FloorSwordIds => _floorIdCache;

        public bool IsSwordOnFloor(int swordId) => _entries.ContainsKey(swordId);

        public bool TryGetFloorPosition(int swordId, out Vector3 worldPos)
        {
            if (_entries.TryGetValue(swordId, out FloorSwordEntry e))
            {
                worldPos = e.LandedPos;
                return true;
            }
            worldPos = Vector3.zero;
            return false;
        }

        public WorkshopInteractable GetInteractable(int swordId)
        {
            return _entries.TryGetValue(swordId, out FloorSwordEntry e) ? e.Interactable : null;
        }

        private void Awake()
        {
            EnsureContainer();
        }

        private void OnDestroy()
        {
            ClearAll(clearPrefs: false);
            if (_container != null)
            {
                if (Application.isPlaying) Destroy(_container.gameObject);
                else DestroyImmediate(_container.gameObject);
                _container = null;
            }
        }

        private void EnsureContainer()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (_container != null) return;
            var go = new GameObject("FloorSwords_RuntimeRoot");
            go.transform.SetParent(null, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            _container = go.transform;
        }

        /// <summary>
        /// Places a sword onto the workshop floor with parabolic toss (PlayMode) or immediate upright landing (EditMode).
        /// </summary>
        public bool DropSword(Sword sword, ForgeEngine engine, Camera cam, Vector3? desiredWorldPos = null, bool animate = true)
        {
            if (sword == null || engine == null) return false;
            EnsureContainer();

            Vector3 startPos;
            Vector3 rawTarget;
            if (cam != null)
            {
                startPos = cam.transform.TransformPoint(new Vector3(0.38f, -0.25f, 0.78f));
                if (desiredWorldPos.HasValue)
                {
                    rawTarget = desiredWorldPos.Value;
                }
                else
                {
                    Vector3 fwd = cam.transform.forward;
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                    fwd.Normalize();
                    rawTarget = new Vector3(cam.transform.position.x, 0f, cam.transform.position.z) + fwd * 1.35f;
                }
                Vector2 camXZ = new Vector2(cam.transform.position.x, cam.transform.position.z);
                Vector2 tgtXZ = new Vector2(rawTarget.x, rawTarget.z);
                Vector2 diff = tgtXZ - camXZ;
                float dist = diff.magnitude;
                if (dist < 0.9f)
                {
                    Vector2 dir = dist > 0.01f ? diff / dist : new Vector2(cam.transform.forward.x, cam.transform.forward.z).normalized;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector2.up;
                    tgtXZ = camXZ + dir * 0.9f;
                }
                else if (dist > 1.8f && !desiredWorldPos.HasValue)
                {
                    tgtXZ = camXZ + (diff / dist) * 1.8f;
                }
                rawTarget = new Vector3(tgtXZ.x, 0f, tgtXZ.y);
            }
            else
            {
                startPos = new Vector3(0f, 1.35f, 0f);
                rawTarget = desiredWorldPos ?? new Vector3(-0.6f, 0f, 0.2f);
            }

            Vector3 landedPos = ClampAndFindLandingSpot(rawTarget, sword.Id);
            FloorSwordEntry entry = CreateOrUpdateEntry(sword, engine, landedPos);
            if (entry == null) return false;

            if (animate && Application.isPlaying)
            {
                entry.IsFlying = true;
                entry.FlyTimer = 0f;
                entry.FlyStartPos = startPos;
                entry.SpinDir = (sword.Id % 2 == 0) ? 1f : -1f;
                entry.RootObj.transform.position = startPos;
            }
            else
            {
                entry.IsFlying = false;
                entry.RootObj.transform.position = entry.LandedPos;
                entry.RootObj.transform.rotation = entry.LandedRot;
                if (Application.isPlaying && WorkshopAudioManager.Instance != null)
                {
                    WorkshopAudioManager.Instance.PlaySwordPlace();
                }
            }

            SaveToPrefs();
            return true;
        }

        /// <summary>
        /// Picks up and removes a floor sword by its Sword.Id.
        /// </summary>
        public bool PickUpFloorSword(int swordId)
        {
            if (!_entries.TryGetValue(swordId, out FloorSwordEntry entry)) return false;
            DestroyEntry(entry);
            _entries.Remove(swordId);
            _floorIdCache.Remove(swordId);
            SaveToPrefs();
            return true;
        }

        /// <summary>
        /// Synchronizes floor swords against Engine.State.Swords, removing any that were tributed,
        /// shattered, vended, or moved into hand/anvil, and refreshing models/glow for remaining ones.
        /// </summary>
        public void SyncWithEngine(ForgeEngine engine, int activeNonFloorSwordId)
        {
            if (engine == null || engine.State == null || engine.State.Swords == null)
            {
                ClearAll(clearPrefs: false);
                return;
            }

            _removeBuffer.Clear();
            bool frenzyActive = engine.State.Frenzy.Active;
            var byId = new Dictionary<int, Sword>(engine.State.Swords.Count);
            for (int i = 0; i < engine.State.Swords.Count; i++)
            {
                Sword s = engine.State.Swords[i];
                if (s != null) byId[s.Id] = s;
            }

            foreach (var kv in _entries)
            {
                int id = kv.Key;
                FloorSwordEntry entry = kv.Value;
                if (!byId.TryGetValue(id, out Sword sw) || sw == null || sw.OnAltar || id == activeNonFloorSwordId)
                {
                    _removeBuffer.Add(id);
                    continue;
                }

                string formId = SwordModelLibrary.ResolveFormId(sw);
                if (entry.FormId != formId || entry.ModelObj == null)
                {
                    RebuildEntryModel(entry, sw);
                }
                UpdateEntryVisuals(entry, sw, frenzyActive);
            }

            if (_removeBuffer.Count > 0)
            {
                for (int i = 0; i < _removeBuffer.Count; i++)
                {
                    int id = _removeBuffer[i];
                    if (_entries.TryGetValue(id, out FloorSwordEntry e))
                    {
                        DestroyEntry(e);
                        _entries.Remove(id);
                        _floorIdCache.Remove(id);
                    }
                }
                SaveToPrefs();
            }
        }

        /// <summary>
        /// Restores persisted floor swords from PlayerPrefs after Engine loads a save.
        /// Automatically discards IDs that no longer exist in Engine.State.Swords or are on the altar.
        /// </summary>
        public void LoadFromPrefs(ForgeEngine engine)
        {
            ClearAll(clearPrefs: false);
            if (engine == null || engine.State == null || engine.State.Swords == null) return;
            string raw = PlayerPrefs.GetString(PrefsKey, string.Empty);
            if (string.IsNullOrEmpty(raw)) return;

            EnsureContainer();
            var byId = new Dictionary<int, Sword>(engine.State.Swords.Count);
            for (int i = 0; i < engine.State.Swords.Count; i++)
            {
                Sword s = engine.State.Swords[i];
                if (s != null && !s.OnAltar) byId[s.Id] = s;
            }

            string[] parts = raw.Split(';');
            bool changed = false;
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(parts[i])) continue;
                string[] cols = parts[i].Split(':');
                if (cols.Length < 1 || !int.TryParse(cols[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                {
                    changed = true;
                    continue;
                }
                if (!byId.TryGetValue(id, out Sword sw))
                {
                    changed = true;
                    continue;
                }

                Vector3 pos;
                if (cols.Length >= 3
                    && float.TryParse(cols[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
                    && float.TryParse(cols[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
                {
                    pos = ClampAndFindLandingSpot(new Vector3(x, 0f, z), id);
                }
                else
                {
                    pos = ClampAndFindLandingSpot(new Vector3(-0.6f, 0f, -0.2f), id);
                }

                FloorSwordEntry entry = CreateOrUpdateEntry(sw, engine, pos);
                if (entry != null)
                {
                    entry.IsFlying = false;
                    entry.RootObj.transform.position = entry.LandedPos;
                    entry.RootObj.transform.rotation = entry.LandedRot;
                }
            }

            if (changed) SaveToPrefs();
        }

        public void SaveToPrefs()
        {
            if (_entries.Count == 0)
            {
                PlayerPrefs.DeleteKey(PrefsKey);
                return;
            }
            var sb = new StringBuilder(_entries.Count * 20);
            bool first = true;
            foreach (var kv in _entries)
            {
                if (!first) sb.Append(';');
                first = false;
                FloorSwordEntry e = kv.Value;
                sb.Append(e.SwordId.ToString(CultureInfo.InvariantCulture))
                  .Append(':')
                  .Append(e.LandedPos.x.ToString("F2", CultureInfo.InvariantCulture))
                  .Append(':')
                  .Append(e.LandedPos.z.ToString("F2", CultureInfo.InvariantCulture));
            }
            PlayerPrefs.SetString(PrefsKey, sb.ToString());
        }

        public void ClearAll(bool clearPrefs)
        {
            foreach (var kv in _entries)
            {
                DestroyEntry(kv.Value);
            }
            _entries.Clear();
            _floorIdCache.Clear();
            if (clearPrefs)
            {
                PlayerPrefs.DeleteKey(PrefsKey);
            }
        }

        /// <summary>
        /// Clamps a candidate landing point into the workshop floor bounds, pushes it >= 0.45m away from
        /// all 7 stations, and spirals outward if another floor sword is within 0.35m.
        /// </summary>
        public Vector3 ClampAndFindLandingSpot(Vector3 candidate, int ignoreSwordId = -1)
        {
            Vector2 basePt = ClampToRoomAndStations(new Vector2(candidate.x, candidate.z));
            if (!OverlapsOtherFloorSword(basePt, ignoreSwordId))
            {
                return new Vector3(basePt.x, 0f, basePt.y);
            }

            // Spiral outward to find nearest free spot
            const int maxSteps = 48;
            for (int step = 1; step <= maxSteps; step++)
            {
                float radius = 0.22f + (step / 8) * 0.26f;
                float angle = step * 0.785398f; // 45 deg increments
                Vector2 probe = basePt + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                probe = ClampToRoomAndStations(probe);
                if (!OverlapsOtherFloorSword(probe, ignoreSwordId))
                {
                    return new Vector3(probe.x, 0f, probe.y);
                }
            }

            return new Vector3(basePt.x, 0f, basePt.y);
        }

        private static Vector2 ClampToRoomAndStations(Vector2 p)
        {
            p.x = Mathf.Clamp(p.x, RoomMinX, RoomMaxX);
            p.y = Mathf.Clamp(p.y, RoomMinZ, RoomMaxZ);

            // Two passes to cleanly resolve corners near adjacent stations
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < StationExclusionCenters.Length; i++)
                {
                    Vector2 c = StationExclusionCenters[i];
                    Vector2 delta = p - c;
                    float dist = delta.magnitude;
                    if (dist < StationClearance)
                    {
                        Vector2 dir = dist > 0.001f ? (delta / dist) : (Vector2.zero - c).normalized;
                        if (dir.sqrMagnitude < 0.001f) dir = Vector2.up;
                        p = c + dir * (StationClearance + 0.03f);
                        p.x = Mathf.Clamp(p.x, RoomMinX, RoomMaxX);
                        p.y = Mathf.Clamp(p.y, RoomMinZ, RoomMaxZ);
                    }
                }
            }

            return p;
        }

        private bool OverlapsOtherFloorSword(Vector2 p, int ignoreSwordId)
        {
            float minSq = SwordMinSpacing * SwordMinSpacing;
            foreach (var kv in _entries)
            {
                if (kv.Key == ignoreSwordId) continue;
                Vector3 op = kv.Value.LandedPos;
                float dx = p.x - op.x;
                float dz = p.y - op.z;
                if (dx * dx + dz * dz < minSq) return true;
            }
            return false;
        }

        private FloorSwordEntry CreateOrUpdateEntry(Sword sword, ForgeEngine engine, Vector3 landedPos)
        {
            if (_entries.TryGetValue(sword.Id, out FloorSwordEntry existing))
            {
                existing.LandedPos = landedPos;
                UpdateEntryVisuals(existing, sword, engine.State.Frenzy.Active);
                return existing;
            }

            var root = new GameObject($"FloorSword_{sword.Id}");
            root.transform.SetParent(_container, false);
            root.transform.position = landedPos;

            float yaw = Mathf.Repeat(sword.Id * 67.3f + landedPos.x * 45f, 360f);
            float lean = 7f + (sword.Id % 5) * 1.6f; // subtle natural upright lean (7..13 deg)
            Quaternion landedRot = Quaternion.Euler(lean, yaw, 0f);
            root.transform.rotation = landedRot;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.55f, 0f);
            col.size = new Vector3(0.30f, 1.10f, 0.30f);

            var wi = root.AddComponent<WorkshopInteractable>();
            wi.kind = InteractableKind.FloorSword;
            wi.swordId = sword.Id;
            wi.slotIndex = 0;

            var holder = new GameObject("SwordModelHolder");
            holder.transform.SetParent(root.transform, false);
            // SwordModelLibrary convention: +X = tip, -X = grip. Rotate Z = -90 so tip plants cleanly into floor & hilt stands up.
            holder.transform.localPosition = new Vector3(0f, 0.56f, 0f);
            holder.transform.localEulerAngles = new Vector3(0f, 0f, -90f);
            holder.transform.localScale = Vector3.one * FloorSwordScale;

            var entry = new FloorSwordEntry
            {
                SwordId = sword.Id,
                RootObj = root,
                ModelHolder = holder.transform,
                Interactable = wi,
                LandedPos = landedPos,
                LandedRot = landedRot
            };

            RebuildEntryModel(entry, sword);
            UpdateEntryVisuals(entry, sword, engine.State.Frenzy.Active);

            _entries[sword.Id] = entry;
            _floorIdCache.Add(sword.Id);
            return entry;
        }

        private void RebuildEntryModel(FloorSwordEntry entry, Sword sword)
        {
            if (entry == null || entry.ModelHolder == null || sword == null) return;
            if (entry.ModelObj != null)
            {
                if (Application.isPlaying) Destroy(entry.ModelObj);
                else DestroyImmediate(entry.ModelObj);
                entry.ModelObj = null;
                entry.Renderers = null;
            }

            string formId = SwordModelLibrary.ResolveFormId(sword);
            entry.FormId = formId;
            entry.ModelHolder.localPosition = new Vector3(0f, 0.56f, 0f);
            entry.ModelObj = SwordModelLibrary.InstantiateSwordModel(formId, entry.ModelHolder, out Renderer[] renderers);
            entry.Renderers = renderers;

            // Align lowest world vertex cleanly to y = 0 so every one of the 78 sculpted swords stands flush on the floor
            if (renderers != null && renderers.Length > 0)
            {
                Vector3 savedPos = entry.RootObj.transform.position;
                Quaternion savedRot = entry.RootObj.transform.rotation;
                entry.RootObj.transform.position = new Vector3(savedPos.x, 0f, savedPos.z);
                entry.RootObj.transform.rotation = Quaternion.identity;

                float minY = float.MaxValue;
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                    {
                        float bMin = renderers[i].bounds.min.y;
                        if (bMin < minY) minY = bMin;
                    }
                }
                if (minY < float.MaxValue)
                {
                    entry.ModelHolder.localPosition += new Vector3(0f, -minY + 0.01f, 0f);
                }

                entry.RootObj.transform.position = savedPos;
                entry.RootObj.transform.rotation = savedRot;
            }
        }

        private void UpdateEntryVisuals(FloorSwordEntry entry, Sword sword, bool frenzyActive)
        {
            if (entry == null || sword == null) return;
            if (entry.Interactable != null)
            {
                SwordFormDef form = sword.GetCurrentForm();
                string name = form != null && !string.IsNullOrEmpty(form.NameZh) ? form.NameZh : "旧剑";
                entry.Interactable.displayName = sword.Level > 0 ? $"{name} (+{sword.Level})" : name;
                entry.Interactable.actionHint = "捡起剑";
            }

            if (entry.Renderers != null && entry.Renderers.Length > 0)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                SwordModelLibrary.ApplyForgeState(
                    entry.Renderers, sword, frenzyActive, false, 0f, _mpb, out _, out _);
            }
        }

        private static void DestroyEntry(FloorSwordEntry entry)
        {
            if (entry == null || entry.RootObj == null) return;
            if (Application.isPlaying) Destroy(entry.RootObj);
            else DestroyImmediate(entry.RootObj);
            entry.RootObj = null;
            entry.ModelObj = null;
            entry.Renderers = null;
        }

        private void Update()
        {
            if (_entries.Count == 0) return;
            float dt = Time.deltaTime;
            foreach (var kv in _entries)
            {
                FloorSwordEntry e = kv.Value;
                if (!e.IsFlying || e.RootObj == null) continue;

                e.FlyTimer += dt;
                float u = Mathf.Clamp01(e.FlyTimer / TossDuration);
                if (u >= 1f)
                {
                    e.IsFlying = false;
                    e.RootObj.transform.position = e.LandedPos;
                    e.RootObj.transform.rotation = e.LandedRot;
                    if (WorkshopAudioManager.Instance != null)
                    {
                        WorkshopAudioManager.Instance.PlaySwordPlace();
                    }
                    continue;
                }

                Vector3 pos = Vector3.Lerp(e.FlyStartPos, e.LandedPos, u);
                float arc = Mathf.Sin(u * Mathf.PI) * 0.48f;
                float bounce = u > 0.85f ? Mathf.Abs(Mathf.Sin((u - 0.85f) / 0.15f * Mathf.PI)) * 0.045f : 0f;
                pos.y += arc + bounce;
                e.RootObj.transform.position = pos;

                float flip = (1f - u) * 240f * e.SpinDir;
                e.RootObj.transform.rotation = e.LandedRot * Quaternion.Euler(flip, 0f, 0f);
            }
        }
    }
}
