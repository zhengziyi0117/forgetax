using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using ForgeTax.Core;
using ForgeTax.Audio;
using ForgeTax.Platform;
#if WEIXINMINIGAME && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Manages v23 #5 + v24 #1/#2: placing held swords upright on the workshop floor and picking them back up.
    /// - Keeps all floor swords strictly inside room bounds and clear of all 7 stations (>= 0.45m)
    ///   and other floor swords (>= 0.35m).
    /// - v24 #1: Generous 0.58 x 1.28 x 0.58m BoxCollider (synced to actual bounds height), ray-snap & radius lookup
    ///   helpers so crosshair aim, touch tap, and proximity button pick up floor swords 100% reliably.
    /// - v24 #2: 1.05x scale, 15-22 deg natural tilt, single static shared-material warm amber anchor ring,
    ///   MPB warm-iron emissive floor (0.16, 0.12, 0.08), and 1 pooled focus PointLight (ZERO material leaks).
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
        public const float FloorSwordScale = 1.05f;
        private const float TossDuration = 0.40f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color WarmIronFloorEmission = new Color(0.16f, 0.12f, 0.08f, 1f);
        private static readonly Color RingBaseColor = new Color(1.0f, 0.78f, 0.38f, 0.42f);

        private static Material _sharedRingMat;
        private static Mesh _sharedRingMesh;

        private static readonly Vector2[] StationExclusionCenters = new Vector2[]
        {
            new Vector2(-3.72f, -3.40f), // Wall sword rack
            new Vector2(-3.72f, -2.65f),
            new Vector2(-3.72f, -1.90f),
            new Vector2(-3.72f, -1.15f),
            new Vector2(-3.72f, -0.40f),
            new Vector2(-3.72f,  0.35f),
            new Vector2(-3.72f,  1.93f), // StarterRelicTable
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
            public BoxCollider Collider;
            public Transform ModelHolder;
            public GameObject ModelObj;
            public Renderer[] Renderers;
            public Renderer RingRenderer;
            public WorkshopInteractable Interactable;
            public Vector3 LandedPos;
            public Quaternion LandedRot;
            public bool IsFlying;
            public float FlyTimer;
            public float FlyDelay;
            public float FlyDuration = TossDuration;
            public bool FlyAngry;
            public Vector3 FlyStartPos;
            public float SpinDir;
            public float RingHoverBlend;
            public bool RingTransformDirty;
            public float LastRingAlpha = -1f;
        }

        private readonly Dictionary<int, FloorSwordEntry> _entries = new Dictionary<int, FloorSwordEntry>(16);
        private readonly Dictionary<int, Sword> _swordByIdCache = new Dictionary<int, Sword>(16);
        private readonly HashSet<int> _floorIdCache = new HashSet<int>();
        private readonly List<int> _removeBuffer = new List<int>(8);
        private MaterialPropertyBlock _mpb;
        private Transform _container;
        private Light _focusLight;
        private Camera _cachedMainCam;
        private int _hoveredSwordId = -1;

        public int Count => _entries.Count;
        public ICollection<int> FloorSwordIds => _floorIdCache;
        public Light FocusLight => _focusLight;
        public static Material SharedRingMaterial => _sharedRingMat;

        public bool IsSwordOnFloor(int swordId) => _entries.ContainsKey(swordId);

        public void SetHoveredSwordId(int swordId)
        {
            _hoveredSwordId = swordId;
            if (!Application.isPlaying)
            {
                UpdateFocusLightAndRings(0f);
            }
        }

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

        /// <summary>
        /// v24 #1: Finds the closest floor sword to a world ray (used as magnetic snap for crosshair & touch taps).
        /// </summary>
        public WorkshopInteractable FindClosestToRay(Ray ray, float maxRayDist = 0.28f, float maxRange = 4.8f)
        {
            if (_entries.Count == 0) return null;
            Vector3 dir = ray.direction.normalized;
            float bestPerpDist = maxRayDist;
            WorkshopInteractable best = null;

            foreach (var kv in _entries)
            {
                FloorSwordEntry e = kv.Value;
                if (e == null || e.Interactable == null || e.RootObj == null || !e.RootObj.activeInHierarchy) continue;

                Vector3 center = e.RootObj.transform.position + new Vector3(0f, 0.58f, 0f);
                Vector3 toCenter = center - ray.origin;
                float proj = Vector3.Dot(toCenter, dir);
                if (proj < 0.05f || proj > maxRange) continue;

                Vector3 closestPt = ray.origin + dir * proj;
                // Check distance to vertical sword segment (y = 0.05 .. 1.25)
                Vector3 basePt = e.RootObj.transform.position;
                float clampedY = Mathf.Clamp(closestPt.y, basePt.y + 0.05f, basePt.y + 1.25f);
                Vector3 swordPt = new Vector3(basePt.x, clampedY, basePt.z);
                float perpDist = Vector3.Distance(closestPt, swordPt);
                if (perpDist <= bestPerpDist)
                {
                    bestPerpDist = perpDist;
                    best = e.Interactable;
                }
            }
            return best;
        }

        /// <summary>
        /// v24 #1: Finds the nearest floor sword within maxRadius (XZ plane) of worldPoint.
        /// Used by OnTouchWorldTap so tapping within 0.60m of a floor sword ALWAYS picks it up and NEVER drops a sword.
        /// </summary>
        public bool TryFindNearestSword(Vector3 worldPoint, float maxRadius, out WorkshopInteractable floorWi)
        {
            floorWi = null;
            if (_entries.Count == 0) return false;
            float bestSq = maxRadius * maxRadius;

            foreach (var kv in _entries)
            {
                FloorSwordEntry e = kv.Value;
                if (e == null || e.Interactable == null || e.RootObj == null || !e.RootObj.activeInHierarchy) continue;

                Vector3 pos = e.IsFlying ? e.RootObj.transform.position : e.LandedPos;
                float dx = pos.x - worldPoint.x;
                float dz = pos.z - worldPoint.z;
                float distSq = dx * dx + dz * dz;
                if (distSq <= bestSq)
                {
                    bestSq = distSq;
                    floorWi = e.Interactable;
                }
            }
            return floorWi != null;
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
                _focusLight = null;
            }
        }

        private void EnsureContainer()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (_container == null)
            {
                var go = new GameObject("FloorSwords_RuntimeRoot");
                go.transform.SetParent(null, false);
                go.transform.position = Vector3.zero;
                go.transform.rotation = Quaternion.identity;
                _container = go.transform;
            }
            if (_focusLight == null && _container != null)
            {
                var lightGo = new GameObject("FloorSword_FocusLight");
                lightGo.transform.SetParent(_container, false);
                lightGo.transform.position = new Vector3(0f, 1.15f, 0f);
                _focusLight = lightGo.AddComponent<Light>();
                _focusLight.type = LightType.Point;
                _focusLight.color = new Color(1.0f, 0.84f, 0.56f);
                _focusLight.intensity = 2.0f;
                _focusLight.range = 2.8f;
                _focusLight.shadows = LightShadows.None;
                _focusLight.enabled = false;
            }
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
                entry.FlyDelay = 0f;
                entry.FlyDuration = TossDuration;
                entry.FlyAngry = false;
                entry.FlyStartPos = startPos;
                entry.SpinDir = (sword.Id % 2 == 0) ? 1f : -1f;
                entry.RootObj.transform.position = startPos;
                entry.RootObj.SetActive(true);
            }
            else
            {
                entry.IsFlying = false;
                entry.RootObj.transform.position = entry.LandedPos;
                entry.RootObj.transform.rotation = entry.LandedRot;
                entry.RootObj.SetActive(true);
                if (Application.isPlaying && WorkshopAudioManager.Instance != null)
                {
                    WorkshopAudioManager.Instance.PlaySwordPlace();
                }
            }

            UpdateFocusLightAndRings(0f);
            SaveToPrefs();
            return true;
        }

        /// <summary>
        /// Spits an overflow morning-delivery sword out of the west-wall delivery chute onto the floor
        /// when the 6-slot wall sword rack is full.
        /// </summary>
        public bool DropSwordFromChute(
            Sword sword,
            ForgeEngine engine,
            Vector3 chuteExitWorld,
            int overflowIndex,
            bool angryThrow,
            bool animate = true,
            bool savePrefs = true)
        {
            if (sword == null || engine == null) return false;
            EnsureContainer();

            // Spread overflow landing spots cleanly in front of the west-wall rack & chute.
            float xSpread = -2.55f + (overflowIndex % 3) * 0.34f + (angryThrow ? 0.25f : 0f);
            float zSpread = -1.95f + (overflowIndex % 4) * 0.48f;
            Vector3 rawTarget = new Vector3(xSpread, 0f, zSpread);
            Vector3 landedPos = ClampAndFindLandingSpot(rawTarget, sword.Id);

            FloorSwordEntry entry = CreateOrUpdateEntry(sword, engine, landedPos);
            if (entry == null) return false;

            if (animate && Application.isPlaying)
            {
                float stagger = angryThrow ? 0.18f : 0.24f;
                entry.IsFlying = true;
                entry.FlyTimer = 0f;
                entry.FlyDelay = 0.08f + Mathf.Max(0, overflowIndex) * stagger;
                entry.FlyDuration = angryThrow ? 0.46f : 0.62f;
                entry.FlyAngry = angryThrow;
                entry.FlyStartPos = chuteExitWorld + new Vector3(0.08f, 0f, ((overflowIndex % 3) - 1) * 0.10f);
                entry.SpinDir = (overflowIndex % 2 == 0) ? 1f : -1f;
                entry.RootObj.transform.position = entry.FlyStartPos;
                entry.RootObj.SetActive(false); // Hidden inside chute until FlyDelay elapses
            }
            else
            {
                entry.IsFlying = false;
                entry.FlyDelay = 0f;
                entry.RootObj.transform.position = entry.LandedPos;
                entry.RootObj.transform.rotation = entry.LandedRot;
                entry.RootObj.SetActive(true);
            }

            UpdateFocusLightAndRings(0f);
            if (savePrefs) SaveToPrefs();
            return true;
        }

        public string ExportPositionsString()
        {
            if (_entries.Count == 0) return "";
            var sb = new StringBuilder(_entries.Count * 28);
            bool first = true;
            foreach (var kv in _entries)
            {
                FloorSwordEntry e = kv.Value;
                if (e == null) continue;
                if (!first) sb.Append(';');
                first = false;
                sb.Append(e.SwordId).Append(',')
                  .Append(e.LandedPos.x.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
                  .Append(e.LandedPos.z.ToString("0.###", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        public void ImportPositionsString(string raw, ForgeEngine engine, bool savePrefs = false)
        {
            ClearAll(clearPrefs: false);
            if (string.IsNullOrWhiteSpace(raw) || engine == null || engine.State == null || engine.State.Swords == null)
            {
                if (savePrefs) SaveToPrefs();
                return;
            }
            EnsureContainer();
            var byId = new Dictionary<int, Sword>(engine.State.Swords.Count);
            for (int i = 0; i < engine.State.Swords.Count; i++)
            {
                Sword s = engine.State.Swords[i];
                if (s != null && !s.OnAltar) byId[s.Id] = s;
            }
            string[] parts = raw.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string[] segs = parts[i].Split(',');
                if (segs.Length != 3) continue;
                if (!int.TryParse(segs[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)) continue;
                if (!float.TryParse(segs[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) continue;
                if (!float.TryParse(segs[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z)) continue;
                if (!byId.TryGetValue(id, out Sword sw)) continue;
                Vector3 pos = ClampAndFindLandingSpot(new Vector3(x, 0f, z), id);
                FloorSwordEntry entry = CreateOrUpdateEntry(sw, engine, pos);
                if (entry != null)
                {
                    entry.IsFlying = false;
                    entry.RootObj.transform.position = entry.LandedPos;
                    entry.RootObj.transform.rotation = entry.LandedRot;
                    entry.RootObj.SetActive(true);
                }
            }
            UpdateFocusLightAndRings(0f);
            if (savePrefs) SaveToPrefs();
        }

        /// <summary>
        /// Picks up and removes a floor sword by its Sword.Id (works even if still mid-flight).
        /// </summary>
        public bool PickUpFloorSword(int swordId)
        {
            if (!_entries.TryGetValue(swordId, out FloorSwordEntry entry)) return false;
            entry.IsFlying = false;
            DestroyEntry(entry);
            _entries.Remove(swordId);
            _floorIdCache.Remove(swordId);
            if (_hoveredSwordId == swordId) _hoveredSwordId = -1;
            UpdateFocusLightAndRings(0f);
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
            _swordByIdCache.Clear();
            for (int i = 0; i < engine.State.Swords.Count; i++)
            {
                Sword s = engine.State.Swords[i];
                if (s != null) _swordByIdCache[s.Id] = s;
            }

            foreach (var kv in _entries)
            {
                int id = kv.Key;
                FloorSwordEntry entry = kv.Value;
                if (!_swordByIdCache.TryGetValue(id, out Sword sw) || sw == null || sw.OnAltar || id == activeNonFloorSwordId)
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

            UpdateFocusLightAndRings(0f);
        }

        /// <summary>
        /// Restores persisted floor swords from PlayerPrefs after Engine loads a save.
        /// Automatically discards IDs that no longer exist in Engine.State.Swords or are on the altar.
        /// </summary>
        public void LoadFromPrefs(ForgeEngine engine)
        {
            ClearAll(clearPrefs: false);
            if (engine == null || engine.State == null || engine.State.Swords == null) return;
            string raw = ReadPrefsRaw();
            if (string.IsNullOrEmpty(raw)) return;

            EnsureContainer();
            _swordByIdCache.Clear();
            for (int i = 0; i < engine.State.Swords.Count; i++)
            {
                Sword s = engine.State.Swords[i];
                if (s != null && !s.OnAltar) _swordByIdCache[s.Id] = s;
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
                if (!_swordByIdCache.TryGetValue(id, out Sword sw))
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

            UpdateFocusLightAndRings(0f);
            if (changed) SaveToPrefs();
        }

        public void SaveToPrefs()
        {
            if (_entries.Count == 0)
            {
                DeletePrefsRaw();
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
            WritePrefsRaw(sb.ToString());
        }

        public void ClearAll(bool clearPrefs)
        {
            foreach (var kv in _entries)
            {
                DestroyEntry(kv.Value);
            }
            _entries.Clear();
            _floorIdCache.Clear();
            _hoveredSwordId = -1;
            if (_focusLight != null) _focusLight.enabled = false;
            if (clearPrefs)
            {
                DeletePrefsRaw();
            }
        }

        private static string ReadPrefsRaw()
        {
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                return WX.StorageGetStringSync(PrefsKey, string.Empty) ?? string.Empty;
#else
                return PlayerPrefs.GetString(PrefsKey, string.Empty);
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[FloorSwordManager] Read failed: " + ex.Message);
                return string.Empty;
            }
        }

        private static void WritePrefsRaw(string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                WX.StorageSetStringSync(PrefsKey, value);
#else
                PlayerPrefs.SetString(PrefsKey, value);
                PlayerPrefs.Save();
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[FloorSwordManager] Write failed: " + ex.Message);
            }
        }

        private static void DeletePrefsRaw()
        {
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                WX.StorageDeleteKeySync(PrefsKey);
#else
                PlayerPrefs.DeleteKey(PrefsKey);
                PlayerPrefs.Save();
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[FloorSwordManager] Delete failed (non-fatal): " + ex.Message);
                try
                {
#if WEIXINMINIGAME && !UNITY_EDITOR
                    WX.StorageSetStringSync(PrefsKey, string.Empty);
#else
                    PlayerPrefs.SetString(PrefsKey, string.Empty);
                    PlayerPrefs.Save();
#endif
                }
                catch { /* ignore secondary fallback error */ }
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

            const int maxSteps = 48;
            for (int step = 1; step <= maxSteps; step++)
            {
                float radius = 0.22f + (step / 8) * 0.26f;
                float angle = step * 0.785398f;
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
                existing.RingTransformDirty = true;
                UpdateEntryVisuals(existing, sword, engine.State.Frenzy.Active);
                return existing;
            }

            EnsureSharedRingAssets();

            var root = new GameObject($"FloorSword_{sword.Id}");
            root.transform.SetParent(_container, false);
            root.transform.position = landedPos;

            float yaw = Mathf.Repeat(sword.Id * 67.3f + landedPos.x * 45f, 360f);
            // v24 #2: 15..22 deg natural display tilt for high top-down visibility
            float lean = 15f + (sword.Id % 5) * 1.75f;
            Quaternion landedRot = Quaternion.Euler(lean, yaw, 0f);
            root.transform.rotation = landedRot;

            // v24 #1: Generous 0.58 x 1.28 x 0.58m pickup collider
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.62f, 0f);
            col.size = new Vector3(0.58f, 1.28f, 0.58f);

            var wi = root.AddComponent<WorkshopInteractable>();
            wi.kind = InteractableKind.FloorSword;
            wi.swordId = sword.Id;
            wi.slotIndex = 0;

            var holder = new GameObject("SwordModelHolder");
            holder.transform.SetParent(root.transform, false);
            holder.transform.localPosition = new Vector3(0f, 0.56f, 0f);
            holder.transform.localEulerAngles = new Vector3(0f, 0f, -90f);
            holder.transform.localScale = Vector3.one * FloorSwordScale;

            // v24 #2: Flat warm-amber glowing ground anchor ring (single process-wide shared material)
            GameObject ringObj = new GameObject("FloorSword_AnchorRing");
            ringObj.transform.SetParent(root.transform, false);
            ringObj.transform.localPosition = new Vector3(0f, 0.015f, 0f);
            ringObj.transform.localRotation = Quaternion.Inverse(landedRot);
            MeshFilter ringMf = ringObj.AddComponent<MeshFilter>();
            ringMf.sharedMesh = _sharedRingMesh;
            MeshRenderer ringMr = ringObj.AddComponent<MeshRenderer>();
            ringMr.sharedMaterial = _sharedRingMat;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;

            var entry = new FloorSwordEntry
            {
                SwordId = sword.Id,
                RootObj = root,
                Collider = col,
                ModelHolder = holder.transform,
                RingRenderer = ringMr,
                Interactable = wi,
                LandedPos = landedPos,
                LandedRot = landedRot,
                RingTransformDirty = true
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

            // Align lowest world vertex cleanly to y = +0.02m and sync BoxCollider height to envelop full sword
            if (renderers != null && renderers.Length > 0)
            {
                Vector3 savedPos = entry.RootObj.transform.position;
                Quaternion savedRot = entry.RootObj.transform.rotation;
                entry.RootObj.transform.position = new Vector3(savedPos.x, 0f, savedPos.z);
                entry.RootObj.transform.rotation = Quaternion.identity;

                float minY = float.MaxValue;
                float maxY = float.MinValue;
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                    {
                        Bounds b = renderers[i].bounds;
                        if (b.min.y < minY) minY = b.min.y;
                        if (b.max.y > maxY) maxY = b.max.y;
                    }
                }
                if (minY < float.MaxValue)
                {
                    entry.ModelHolder.localPosition += new Vector3(0f, -minY + 0.02f, 0f);
                    float actualHeight = Mathf.Max(0f, maxY - minY);
                    if (entry.Collider != null)
                    {
                        float colHeight = Mathf.Max(1.28f, actualHeight + 0.16f);
                        entry.Collider.size = new Vector3(0.58f, colHeight, 0.58f);
                        entry.Collider.center = new Vector3(0f, colHeight * 0.5f, 0f);
                    }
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

                // v24 #2: Warm-iron emissive floor via MPB (0.16, 0.12, 0.08) — lifts dark blades off black stone, zero leak!
                for (int i = 0; i < entry.Renderers.Length; i++)
                {
                    Renderer r = entry.Renderers[i];
                    if (r == null) continue;
                    Material shared = r.sharedMaterial;
                    if (shared == null || !shared.HasProperty(EmissionColorId)) continue;

                    r.GetPropertyBlock(_mpb);
                    Color existing = _mpb.HasColor(EmissionColorId)
                        ? _mpb.GetColor(EmissionColorId)
                        : shared.GetColor(EmissionColorId);
                    Color floored = new Color(
                        Mathf.Max(existing.r, WarmIronFloorEmission.r),
                        Mathf.Max(existing.g, WarmIronFloorEmission.g),
                        Mathf.Max(existing.b, WarmIronFloorEmission.b),
                        1f);
                    _mpb.SetColor(EmissionColorId, floored);
                    r.SetPropertyBlock(_mpb);
                }
            }
        }

        private static void EnsureSharedRingAssets()
        {
            if (_sharedRingMesh == null)
            {
                _sharedRingMesh = BuildRingMesh(segments: 28, innerRadius: 0.235f, outerRadius: 0.295f);
            }
            if (_sharedRingMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Unlit/Transparent")
                    ?? Shader.Find("Sprites/Default");
                _sharedRingMat = new Material(sh)
                {
                    name = "Mat_FloorSword_AnchorRing_Shared",
                    hideFlags = HideFlags.DontSave
                };
                // Configure transparent blending cleanly for URP/Unlit
                if (_sharedRingMat.HasProperty("_Surface")) _sharedRingMat.SetFloat("_Surface", 1f);
                if (_sharedRingMat.HasProperty("_Blend")) _sharedRingMat.SetFloat("_Blend", 0f);
                if (_sharedRingMat.HasProperty("_SrcBlend")) _sharedRingMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (_sharedRingMat.HasProperty("_DstBlend")) _sharedRingMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                if (_sharedRingMat.HasProperty("_ZWrite")) _sharedRingMat.SetInt("_ZWrite", 0);
                if (_sharedRingMat.HasProperty("_Cull")) _sharedRingMat.SetInt("_Cull", (int)CullMode.Off);
                _sharedRingMat.SetOverrideTag("RenderType", "Transparent");
                _sharedRingMat.renderQueue = (int)RenderQueue.Transparent;
                _sharedRingMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (_sharedRingMat.HasProperty(BaseColorId)) _sharedRingMat.SetColor(BaseColorId, RingBaseColor);
                if (_sharedRingMat.HasProperty(ColorId)) _sharedRingMat.SetColor(ColorId, RingBaseColor);
            }
        }

        private static Mesh BuildRingMesh(int segments, float innerRadius, float outerRadius)
        {
            Mesh mesh = new Mesh { name = "FloorSword_AnchorRingMesh" };
            int vertCount = segments * 2;
            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] tris = new int[segments * 6];

            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                int vi = i * 2;
                verts[vi] = new Vector3(c * innerRadius, 0f, s * innerRadius);
                verts[vi + 1] = new Vector3(c * outerRadius, 0f, s * outerRadius);
                norms[vi] = Vector3.up;
                norms[vi + 1] = Vector3.up;
                uvs[vi] = new Vector2(i / (float)segments, 0f);
                uvs[vi + 1] = new Vector2(i / (float)segments, 1f);

                int next = ((i + 1) % segments) * 2;
                int ti = i * 6;
                tris[ti] = vi;
                tris[ti + 1] = next + 1;
                tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi;
                tris[ti + 4] = next;
                tris[ti + 5] = next + 1;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void DestroyEntry(FloorSwordEntry entry)
        {
            if (entry == null || entry.RootObj == null) return;
            if (Application.isPlaying) Destroy(entry.RootObj);
            else DestroyImmediate(entry.RootObj);
            entry.RootObj = null;
            entry.ModelObj = null;
            entry.Renderers = null;
            entry.RingRenderer = null;
            entry.Collider = null;
        }

        private void Update()
        {
            if (_entries.Count == 0)
            {
                if (_focusLight != null && _focusLight.enabled) _focusLight.enabled = false;
                return;
            }

            float dt = Time.deltaTime;
            foreach (var kv in _entries)
            {
                FloorSwordEntry e = kv.Value;
                if (!e.IsFlying || e.RootObj == null) continue;

                if (e.FlyDelay > 0f)
                {
                    e.FlyDelay -= dt;
                    if (e.FlyDelay > 0f) continue;
                    if (!e.RootObj.activeSelf) e.RootObj.SetActive(true);
                }
                else if (!e.RootObj.activeSelf)
                {
                    e.RootObj.SetActive(true);
                }

                float dur = Mathf.Max(0.15f, e.FlyDuration);
                e.FlyTimer += dt;
                float u = Mathf.Clamp01(e.FlyTimer / dur);
                if (u >= 1f)
                {
                    e.IsFlying = false;
                    e.RingTransformDirty = true;
                    e.RootObj.transform.position = e.LandedPos;
                    e.RootObj.transform.rotation = e.LandedRot;
                    if (WorkshopAudioManager.Instance != null)
                    {
                        WorkshopAudioManager.Instance.PlaySwordPlace();
                    }
                    continue;
                }

                Vector3 pos = Vector3.Lerp(e.FlyStartPos, e.LandedPos, u);
                float arc = Mathf.Sin(u * Mathf.PI) * (e.FlyAngry ? 0.65f : 0.48f);
                float bounce = u > 0.85f ? Mathf.Abs(Mathf.Sin((u - 0.85f) / 0.15f * Mathf.PI)) * (e.FlyAngry ? 0.08f : 0.045f) : 0f;
                pos.y += arc + bounce;
                e.RootObj.transform.position = pos;

                float flip = (1f - u) * (e.FlyAngry ? 420f : 240f) * e.SpinDir;
                e.RootObj.transform.rotation = e.LandedRot * Quaternion.Euler(flip, 0f, 0f);
            }

            UpdateFocusLightAndRings(dt);
        }

        private void UpdateFocusLightAndRings(float dt)
        {
            if (_entries.Count == 0)
            {
                if (_focusLight != null) _focusLight.enabled = false;
                return;
            }
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            float breath = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (Mathf.PI * 2f / 2.4f));
            float baseAlpha = Mathf.Lerp(0.24f, 0.38f, breath);

            if (_cachedMainCam == null) _cachedMainCam = Camera.main;
            Vector3 refPos = _cachedMainCam != null ? _cachedMainCam.transform.position : Vector3.zero;
            FloorSwordEntry focusEntry = null;
            float bestDistSq = float.MaxValue;

            foreach (var kv in _entries)
            {
                FloorSwordEntry e = kv.Value;
                if (e == null || e.RootObj == null) continue;

                bool isHovered = e.SwordId == _hoveredSwordId;
                e.RingHoverBlend = dt > 0f
                    ? Mathf.MoveTowards(e.RingHoverBlend, isHovered ? 1f : 0f, dt * 6f)
                    : (isHovered ? 1f : 0f);

                if (e.RingRenderer != null)
                {
                    // Keep anchor ring flush horizontally on the floor at y = 0.015 even if sword is leaned or flying
                    if (e.IsFlying || e.RingTransformDirty)
                    {
                        e.RingRenderer.transform.position = new Vector3(e.LandedPos.x, 0.015f, e.LandedPos.z);
                        e.RingRenderer.transform.rotation = Quaternion.identity;
                        if (!e.IsFlying) e.RingTransformDirty = false;
                    }

                    float alpha = Mathf.Lerp(baseAlpha, 0.68f, e.RingHoverBlend);
                    // Skip MPB writes when alpha is unchanged (~breathing updates ~every few frames only).
                    if (Mathf.Abs(alpha - e.LastRingAlpha) > 0.008f)
                    {
                        Color ringCol = new Color(RingBaseColor.r, RingBaseColor.g, RingBaseColor.b, alpha);
                        _mpb.Clear();
                        _mpb.SetColor(BaseColorId, ringCol);
                        _mpb.SetColor(ColorId, ringCol);
                        e.RingRenderer.SetPropertyBlock(_mpb);
                        e.LastRingAlpha = alpha;
                    }
                }

                if (isHovered)
                {
                    focusEntry = e;
                    bestDistSq = -1f;
                }
                else if (bestDistSq >= 0f)
                {
                    Vector3 p = e.LandedPos;
                    float dx = p.x - refPos.x;
                    float dz = p.z - refPos.z;
                    float dSq = dx * dx + dz * dz;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        focusEntry = e;
                    }
                }
            }

            if (_focusLight != null && focusEntry != null)
            {
                _focusLight.enabled = true;
                Vector3 targetLightPos = new Vector3(focusEntry.LandedPos.x, 1.15f, focusEntry.LandedPos.z);
                if (dt > 0f && Application.isPlaying)
                {
                    _focusLight.transform.position = Vector3.Lerp(_focusLight.transform.position, targetLightPos, Mathf.Clamp01(dt * 10f));
                }
                else
                {
                    _focusLight.transform.position = targetLightPos;
                }
            }
        }
    }
}
