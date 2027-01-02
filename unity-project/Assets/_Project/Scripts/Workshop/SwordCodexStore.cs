using System;
using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Platform;
#if WEIXINMINIGAME && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace ForgeTax.Workshop
{
    [Serializable]
    public sealed class SwordCodexRecord
    {
        public string FormId;
        public bool Unlocked;
        public int BestLevel;
        public long BestValue;
        public int TimesSeen;
        public int FirstUnlockedDay;
    }

    public interface ISwordCodexProvider
    {
        int TotalCount { get; }
        int UnlockedCount { get; }
        SwordFormDef[] GetAllForms();
        SwordCodexRecord GetRecord(string formId);
        bool TryGetSavedRunSummary(out int day, out long gold, out int relicCount);
    }

    /// <summary>
    /// v24 #5: Persistent 78-sword codex store independent of single-run saves.
    /// - Persists under PlayerPrefs / WX storage key "forgetax_sword_codex_v1".
    /// - NEVER cleared when starting a new run / restarting Day 1.
    /// - Automatically records every acquired, forged, or morphed sword form across all 78 SwordForms.
    /// </summary>
    public sealed class SwordCodexStore : MonoBehaviour, ISwordCodexProvider
    {
        public const string PrefsKey = "forgetax_sword_codex_v1";
        public const string MerchantValueMigratedKey = "forgetax_sword_codex_merchant_val_v2_migrated";
        public const int CurrentSchemaVersion = 2;
        private const float SaveDebounceInterval = 0.75f;

        [Serializable]
        private sealed class CodexSavePayload
        {
            public int SchemaVersion = 0;
            public List<SwordCodexRecord> Records = new List<SwordCodexRecord>();
        }

        private readonly Dictionary<string, SwordCodexRecord> _records = new Dictionary<string, SwordCodexRecord>(96);
        private readonly HashSet<(int, string)> _seenSwordFormKeys = new HashSet<(int, string)>();
        private string _cachedSummaryJson;
        private bool _cachedHasSummary;
        private int _cachedDay = 1;
        private long _cachedGold;
        private int _cachedRelics;
        private bool _loaded;
        private bool _dirty;
        private float _saveTimer;

        public event Action<int, int> OnCodexChanged;

        public int TotalCount => SwordForms.All.Length;

        public int UnlockedCount
        {
            get
            {
                EnsureLoaded();
                int count = 0;
                foreach (var kv in _records)
                {
                    if (kv.Value != null && kv.Value.Unlocked) count++;
                }
                return count;
            }
        }

        private void Awake()
        {
            EnsureLoaded();
        }

        private void Update()
        {
            if (!_dirty) return;
            _saveTimer += Time.unscaledDeltaTime;
            if (_saveTimer >= SaveDebounceInterval)
            {
                FlushSave();
            }
        }

        private void OnDisable()
        {
            FlushSave();
        }

        private void OnDestroy()
        {
            FlushSave();
        }

        public void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _records.Clear();

            string raw = ReadRawStorage();
            int loadedSchemaVersion = 0;
            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    CodexSavePayload payload = JsonUtility.FromJson<CodexSavePayload>(raw);
                    if (payload != null)
                    {
                        loadedSchemaVersion = payload.SchemaVersion;
                        if (payload.Records != null)
                        {
                            for (int i = 0; i < payload.Records.Count; i++)
                            {
                                SwordCodexRecord r = payload.Records[i];
                                if (r != null && !string.IsNullOrEmpty(r.FormId))
                                {
                                    _records[r.FormId] = r;
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[SwordCodexStore] Failed to parse codex JSON: " + ex.Message);
                }
            }

            // One-time migration for pre-PR#10 codex entries whose merchant-line BestValue was doubled.
            // Guarded by both payload SchemaVersion >= 2 and persistent MerchantValueMigratedKey flag
            // so it never runs twice.
            bool alreadyMigrated = loadedSchemaVersion >= CurrentSchemaVersion || ReadMigrationFlag();
            if (!alreadyMigrated)
            {
                bool anyHalved = false;
                foreach (var kv in _records)
                {
                    SwordCodexRecord rec = kv.Value;
                    if (rec != null && rec.BestValue > 0 && IsMerchantFormId(rec.FormId))
                    {
                        rec.BestValue = Math.Max(1L, (long)Math.Round(rec.BestValue * 0.5, MidpointRounding.AwayFromZero));
                        anyHalved = true;
                    }
                }
                WriteMigrationFlag(true);
                if (anyHalved || _records.Count > 0)
                {
                    _dirty = true;
                    FlushSave();
                }
            }
        }

        private static bool IsMerchantFormId(string formId)
        {
            if (string.IsNullOrEmpty(formId)) return false;
            SwordFormDef[] all = SwordForms.All;
            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].Id, formId, StringComparison.Ordinal))
                    return all[i].Source == SwordSource.Merchant;
            }
            return false;
        }

        private static bool ReadMigrationFlag()
        {
#if WEIXINMINIGAME && !UNITY_EDITOR
            try { return WX.StorageGetIntSync(MerchantValueMigratedKey, 0) != 0; } catch { }
#endif
            try { return PlayerPrefs.GetInt(MerchantValueMigratedKey, 0) != 0; } catch { return false; }
        }

        private static void WriteMigrationFlag(bool migrated)
        {
            int val = migrated ? 1 : 0;
#if WEIXINMINIGAME && !UNITY_EDITOR
            try { WX.StorageSetIntSync(MerchantValueMigratedKey, val); } catch { }
#endif
            try { PlayerPrefs.SetInt(MerchantValueMigratedKey, val); PlayerPrefs.Save(); } catch { }
        }

        public SwordFormDef[] GetAllForms()
        {
            return SwordForms.All;
        }

        public SwordCodexRecord GetRecord(string formId)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(formId)) return CreateEmptyRecord(string.Empty);
            if (_records.TryGetValue(formId, out SwordCodexRecord rec) && rec != null)
            {
                return rec;
            }
            return CreateEmptyRecord(formId);
        }

        public void ResetSessionSeenKeys()
        {
            _seenSwordFormKeys.Clear();
            _cachedSummaryJson = null;
            _cachedHasSummary = false;
        }

        public bool TryGetSavedRunSummary(out int day, out long gold, out int relicCount)
        {
            day = 1;
            gold = 0;
            relicCount = 0;

            string json = SaveService.LoadJson();
            if (string.IsNullOrEmpty(json))
            {
                _cachedSummaryJson = null;
                _cachedHasSummary = false;
                return false;
            }

            if (string.Equals(json, _cachedSummaryJson, StringComparison.Ordinal))
            {
                day = _cachedDay;
                gold = _cachedGold;
                relicCount = _cachedRelics;
                return _cachedHasSummary;
            }

            try
            {
                ForgeEngine probeEngine = new ForgeEngine();
                if (!probeEngine.LoadFromJson(json) || probeEngine.State == null || probeEngine.State.GameOver)
                {
                    _cachedSummaryJson = json;
                    _cachedHasSummary = false;
                    return false;
                }

                _cachedSummaryJson = json;
                _cachedHasSummary = true;
                _cachedDay = Mathf.Max(1, probeEngine.State.Day);
                _cachedGold = probeEngine.State.Gold;
                _cachedRelics = probeEngine.State.Relics != null ? probeEngine.State.Relics.Count : 0;

                day = _cachedDay;
                gold = _cachedGold;
                relicCount = _cachedRelics;
                return true;
            }
            catch
            {
                _cachedSummaryJson = json;
                _cachedHasSummary = false;
                return false;
            }
        }

        /// <summary>
        /// Synchronizes all swords currently in Engine.State.Swords into the persistent codex.
        /// Deduplicates per-session (Sword.Id + FormId) so repeated RefreshAll calls never inflate TimesSeen.
        /// </summary>
        public bool SyncInventory(ForgeEngine engine)
        {
            EnsureLoaded();
            if (engine == null || engine.State == null || engine.State.Swords == null) return false;

            int day = Mathf.Max(1, engine.State.Day);
            bool anyChanged = false;
            for (int i = 0; i < engine.State.Swords.Count; i++)
            {
                Sword sw = engine.State.Swords[i];
                if (sw == null) continue;
                string formId = SwordModelLibrary.ResolveFormId(sw);
                bool isFirstSightForSword = _seenSwordFormKeys.Add((sw.Id, formId));
                if (RecordSwordInternal(sw, formId, day, engine, incrementCount: isFirstSightForSword))
                {
                    anyChanged = true;
                }
            }

            if (anyChanged)
            {
                MarkDirty();
                OnCodexChanged?.Invoke(UnlockedCount, TotalCount);
            }
            return anyChanged;
        }

        /// <summary>
        /// Records a sword immediately after a forge strike (tracks new forms, max +N level, max value, and forge count).
        /// </summary>
        public bool RecordForgeResult(Sword sword, int currentDay, ForgeEngine engine = null)
        {
            EnsureLoaded();
            if (sword == null) return false;
            string formId = SwordModelLibrary.ResolveFormId(sword);
            _seenSwordFormKeys.Add((sword.Id, formId));

            bool changed = RecordSwordInternal(sword, formId, Mathf.Max(1, currentDay), engine, incrementCount: true);
            if (changed)
            {
                MarkDirty();
                OnCodexChanged?.Invoke(UnlockedCount, TotalCount);
            }
            return changed;
        }

        /// <summary>
        /// Explicitly unlocks/records a form (also useful for deterministic probes).
        /// </summary>
        public void RecordFormDirect(string formId, int level, long value, int day, bool saveImmediately = false)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(formId)) return;
            bool changed = RecordValuesInternal(formId, level, value, Mathf.Max(1, day), incrementCount: true);
            if (changed)
            {
                MarkDirty();
                if (saveImmediately) FlushSave();
                OnCodexChanged?.Invoke(UnlockedCount, TotalCount);
            }
        }

        public void FlushSave()
        {
            if (!_dirty || !_loaded) return;
            _dirty = false;
            _saveTimer = 0f;

            var payload = new CodexSavePayload { SchemaVersion = CurrentSchemaVersion };
            foreach (var kv in _records)
            {
                if (kv.Value != null && !string.IsNullOrEmpty(kv.Value.FormId))
                {
                    payload.Records.Add(kv.Value);
                }
            }

            string json = JsonUtility.ToJson(payload);
            WriteRawStorage(json);
        }

        /// <summary>
        /// Reloads from persistent storage (used by probes to verify persistence across restarts).
        /// </summary>
        public void ReloadFromStorage()
        {
            _loaded = false;
            _dirty = false;
            _saveTimer = 0f;
            EnsureLoaded();
        }

        private bool RecordSwordInternal(Sword sword, string formId, int day, ForgeEngine engine, bool incrementCount)
        {
            if (sword == null || string.IsNullOrEmpty(formId)) return false;
            int bestLv = Mathf.Max(sword.Level, sword.PeakLevel);
            long val = engine != null ? Math.Max(sword.PeakValue, engine.GetSwordValue(sword)) : sword.PeakValue;
            return RecordValuesInternal(formId, bestLv, val, day, incrementCount);
        }

        private bool RecordValuesInternal(string formId, int level, long value, int day, bool incrementCount)
        {
            bool changed = false;
            if (!_records.TryGetValue(formId, out SwordCodexRecord rec) || rec == null)
            {
                rec = CreateEmptyRecord(formId);
                _records[formId] = rec;
                changed = true;
            }

            if (!rec.Unlocked)
            {
                rec.Unlocked = true;
                rec.FirstUnlockedDay = day;
                changed = true;
            }
            if (level > rec.BestLevel)
            {
                rec.BestLevel = level;
                changed = true;
            }
            if (value > rec.BestValue)
            {
                rec.BestValue = value;
                changed = true;
            }
            if (incrementCount || rec.TimesSeen == 0)
            {
                rec.TimesSeen++;
                changed = true;
            }

            return changed;
        }

        private void MarkDirty()
        {
            _dirty = true;
            _saveTimer = 0f;
            if (!Application.isPlaying)
            {
                FlushSave();
            }
        }

        private static SwordCodexRecord CreateEmptyRecord(string formId)
        {
            return new SwordCodexRecord
            {
                FormId = formId ?? string.Empty,
                Unlocked = false,
                BestLevel = 0,
                BestValue = 0,
                TimesSeen = 0,
                FirstUnlockedDay = 0
            };
        }

        private static string ReadRawStorage()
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
                Debug.LogWarning("[SwordCodexStore] Read failed: " + ex.Message);
                return string.Empty;
            }
        }

        private static void WriteRawStorage(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                WX.StorageSetStringSync(PrefsKey, json);
#else
                PlayerPrefs.SetString(PrefsKey, json);
                PlayerPrefs.Save();
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SwordCodexStore] Write failed: " + ex.Message);
            }
        }
    }
}
