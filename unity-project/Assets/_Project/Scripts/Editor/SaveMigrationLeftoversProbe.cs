using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.Editor
{
    /// <summary>
    /// Targeted probe for save migration leftovers:
    /// 1) a88a76b-era saves (no saveVersion, no valueMult): merchant PeakValue migration using real exported saves.
    /// 2) PR #9-format saves (no saveVersion, has valueMult): PendingShatter.PeakValue + Stats.MaxSwordValue migration.
    /// 3) SwordCodexStore one-time guarded migration + idempotency across reloads.
    /// 4) ResolveProbeOutPath + zero hard-coded /workspace paths in probe/verifier scripts.
    /// </summary>
    public static class SaveMigrationLeftoversProbe
    {
        public static void RunStandaloneCli()
        {
            string outDir = WorkshopGameplayProbe.ResolveProbeOutPath();
            Directory.CreateDirectory(outDir);
            string realSavesDir = GetArg("-realSavesDir");
            bool runWebgl = string.Equals(GetArg("-webglCompile"), "true", StringComparison.OrdinalIgnoreCase);

            var lines = new List<string>();
            int pass = 0, fail = 0;
            void Check(bool ok, string msg)
            {
                if (ok) { pass++; lines.Add("[PASS] " + msg); Debug.Log("[SaveMigProbe] PASS: " + msg); }
                else { fail++; lines.Add("[FAIL] " + msg); Debug.LogError("[SaveMigProbe] FAIL: " + msg); }
            }

            RunChecks(Check, lines, realSavesDir);

            if (runWebgl)
            {
                CheckWebglCompile(Check);
            }

            string summary = $"SUMMARY: {pass} passed, {fail} failed";
            lines.Add(summary);
            Debug.Log("[SaveMigProbe] " + summary);
            File.WriteAllLines(Path.Combine(outDir, "save_migration_probe_report.txt"), lines);
            if (fail > 0) throw new Exception("[SaveMigProbe] " + summary);
        }

        public static void RunChecks(Action<bool, string> check, List<string> logLines = null, string realSavesDir = null)
        {
            void LogInfo(string s) { Debug.Log("[SaveMigProbe] " + s); if (logLines != null) logLines.Add("[INFO] " + s); }

            // --- 1 & 2. Real exported saves (if -realSavesDir provided) ---
            if (!string.IsNullOrEmpty(realSavesDir) && Directory.Exists(realSavesDir))
            {
                string a88Path = Path.Combine(realSavesDir, "a88a76b_merchant_plus8_real_save.json");
                if (File.Exists(a88Path))
                {
                    string raw = File.ReadAllText(a88Path);
                    check(!raw.Contains("\"saveVersion\"") && !raw.Contains("\"valueMult\""),
                        "Real a88a76b save has neither saveVersion nor valueMult");
                    var eng = new ForgeEngine();
                    check(eng.LoadFromJson(raw), "Real a88a76b save loads cleanly");
                    Sword deliv = null, merch8 = null, merchDrop = null;
                    foreach (var sw in eng.State.Swords)
                    {
                        if (sw.Source == SwordSource.Delivered && sw.Level == 5) deliv = sw;
                        else if (sw.Source == SwordSource.Merchant && sw.Level == 8 && sw.PeakLevel == 8) merch8 = sw;
                        else if (sw.Source == SwordSource.Merchant && sw.Level == 5 && sw.PeakLevel == 8) merchDrop = sw;
                    }
                    LogInfo($"[Real a88a76b] deliv+5 peak={deliv?.PeakValue} (before=2430); merch+8 val={eng.GetSwordValue(merch8)} peak={merch8?.PeakValue} vMult={merch8?.ValueMult} (before peak=32805); merchDrop(+8->+5) val={eng.GetSwordValue(merchDrop)} peak={merchDrop?.PeakValue} (before peak=32805)");
                    check(deliv != null && deliv.PeakValue == 2430, $"Real a88a76b delivered +5 peak untouched (2430, got {deliv?.PeakValue})");
                    check(merch8 != null && Math.Abs(merch8.ValueMult - 1.0) < 1e-9 && merch8.PeakValue == 16403,
                        $"Real a88a76b merchant +8 migrated: PeakValue 32805->16403, ValueMult=1.0 (got peak={merch8?.PeakValue}, vMult={merch8?.ValueMult})");
                    check(merchDrop != null && merchDrop.PeakValue == 16403,
                        $"Real a88a76b down-leveled merchant (+8->+5) migrated: PeakValue 32805->16403 (got {merchDrop?.PeakValue})");
                    // Re-save (saveVersion=2) and reload -> must NOT double-halve
                    var engReload = new ForgeEngine();
                    string resaved = eng.SaveToJson();
                    check(engReload.LoadFromJson(resaved), "Real a88a76b re-saved JSON reloads");
                    Sword merch8Re = engReload.State.Swords.Find(x => x.Id == merch8.Id);
                    check(merch8Re != null && merch8Re.PeakValue == 16403 && Math.Abs(merch8Re.ValueMult - 1.0) < 1e-9,
                        $"Real a88a76b re-load idempotent (peak={merch8Re?.PeakValue}, vMult={merch8Re?.ValueMult})");
                }

                string pr9Path = Path.Combine(realSavesDir, "pr9_85e25e0_merchant_plus8_real_save.json");
                if (File.Exists(pr9Path))
                {
                    string raw = File.ReadAllText(pr9Path);
                    check(!raw.Contains("\"saveVersion\"") && raw.Contains("\"valueMult\""),
                        "Real PR #9 (85e25e0) save has no saveVersion and HAS valueMult");
                    var eng = new ForgeEngine();
                    check(eng.LoadFromJson(raw), "Real PR #9 +8 merchant save loads cleanly");
                    Sword merch8 = eng.State.Swords.Find(x => x.Source == SwordSource.Merchant && x.Level == 8);
                    LogInfo($"[Real PR#9 +8] merch+8 val={eng.GetSwordValue(merch8)} peak={merch8?.PeakValue} vMult={merch8?.ValueMult} (before peak=32805, vMult=2); stats.MaxSwordValue={eng.State.Stats.MaxSwordValue} (before=32805)");
                    check(merch8 != null && Math.Abs(merch8.ValueMult - 1.0) < 1e-9 && merch8.PeakValue == 16403,
                        $"Real PR #9 merchant +8 migrated: ValueMult 2->1, PeakValue 32805->16403 (got vMult={merch8?.ValueMult}, peak={merch8?.PeakValue})");
                    check(eng.State.Stats.MaxSwordValue == 16403,
                        $"Real PR #9 Stats.MaxSwordValue migrated: 32805->16403 (got {eng.State.Stats.MaxSwordValue})");
                    var engReload = new ForgeEngine();
                    check(engReload.LoadFromJson(eng.SaveToJson()), "Real PR #9 re-saved JSON reloads");
                    check(engReload.State.Stats.MaxSwordValue == 16403,
                        $"Real PR #9 re-load Stats.MaxSwordValue idempotent (got {engReload.State.Stats.MaxSwordValue})");
                }

                string pr9ShatterPath = Path.Combine(realSavesDir, "pr9_85e25e0_pending_shatter_real_save.json");
                if (File.Exists(pr9ShatterPath))
                {
                    string raw = File.ReadAllText(pr9ShatterPath);
                    var eng = new ForgeEngine();
                    check(eng.LoadFromJson(raw), "Real PR #9 PendingShatter save loads cleanly");
                    LogInfo($"[Real PR#9 PendingShatter] pendingPeak={eng.State.PendingShatter?.PeakValue} (before=32805); stats.MaxSwordValue={eng.State.Stats.MaxSwordValue} (before=32805)");
                    check(eng.State.PendingShatter != null && eng.State.PendingShatter.PeakValue == 16403,
                        $"Real PR #9 PendingShatter.PeakValue migrated: 32805->16403 (got {eng.State.PendingShatter?.PeakValue})");
                    check(eng.State.Stats.MaxSwordValue == 16403,
                        $"Real PR #9 PendingShatter Stats.MaxSwordValue migrated: 32805->16403 (got {eng.State.Stats.MaxSwordValue})");
                    var engReload = new ForgeEngine();
                    check(engReload.LoadFromJson(eng.SaveToJson()), "Real PR #9 PendingShatter re-saved reloads");
                    check(engReload.State.PendingShatter.PeakValue == 16403 && engReload.State.Stats.MaxSwordValue == 16403,
                        "Real PR #9 PendingShatter re-load idempotent");
                }
            }

            // --- 3. SwordCodexStore one-time migration + idempotency ---
            string prevCodex = PlayerPrefs.HasKey(SwordCodexStore.PrefsKey) ? PlayerPrefs.GetString(SwordCodexStore.PrefsKey, "") : null;
            bool hadMigFlag = PlayerPrefs.HasKey(SwordCodexStore.MerchantValueMigratedKey);
            int prevMigFlag = hadMigFlag ? PlayerPrefs.GetInt(SwordCodexStore.MerchantValueMigratedKey, 0) : 0;
            GameObject tmpGo = new GameObject("SaveMigCodexProbeTmp");
            try
            {
                // Seed legacy codex JSON (no SchemaVersion, no migration flag) with 2 merchant forms + 1 delivered form
                string legacyCodexJson = "{\"Records\":["
                    + "{\"FormId\":\"club_that_refuses_to_break\",\"Unlocked\":true,\"BestLevel\":8,\"BestValue\":32805,\"TimesSeen\":2,\"FirstUnlockedDay\":3},"
                    + "{\"FormId\":\"fallen_branch\",\"Unlocked\":true,\"BestLevel\":0,\"BestValue\":400,\"TimesSeen\":1,\"FirstUnlockedDay\":3},"
                    + "{\"FormId\":\"iron_sword\",\"Unlocked\":true,\"BestLevel\":5,\"BestValue\":2430,\"TimesSeen\":4,\"FirstUnlockedDay\":1}"
                    + "]}";
                PlayerPrefs.DeleteKey(SwordCodexStore.MerchantValueMigratedKey);
                PlayerPrefs.SetString(SwordCodexStore.PrefsKey, legacyCodexJson);
                PlayerPrefs.Save();

                SwordCodexStore store = tmpGo.AddComponent<SwordCodexStore>();
                store.ReloadFromStorage();
                long m8After = store.GetRecord("club_that_refuses_to_break").BestValue;
                long m0After = store.GetRecord("fallen_branch").BestValue;
                long d5After = store.GetRecord("iron_sword").BestValue;
                LogInfo($"[SwordCodexStore] pass1: club_that_refuses_to_break 32805->{m8After}, fallen_branch 400->{m0After}, iron_sword(delivered) 2430->{d5After}, flag={PlayerPrefs.GetInt(SwordCodexStore.MerchantValueMigratedKey, 0)}");
                check(m8After == 16403 && m0After == 200,
                    $"SwordCodexStore migrates merchant-line BestValue once (32805->{m8After}, 400->{m0After})");
                check(d5After == 2430,
                    $"SwordCodexStore leaves delivered-line BestValue untouched (2430->{d5After})");
                check(PlayerPrefs.GetInt(SwordCodexStore.MerchantValueMigratedKey, 0) == 1,
                    "SwordCodexStore sets one-time migration guard flag");

                // Reload 2 more times -> must be 100% idempotent (never double-halve)
                store.ReloadFromStorage();
                store.ReloadFromStorage();
                long m8Reload = store.GetRecord("club_that_refuses_to_break").BestValue;
                long m0Reload = store.GetRecord("fallen_branch").BestValue;
                check(m8Reload == 16403 && m0Reload == 200,
                    $"SwordCodexStore reload idempotent across 3 loads (m8={m8Reload}, m0={m0Reload})");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tmpGo);
                if (prevCodex != null) PlayerPrefs.SetString(SwordCodexStore.PrefsKey, prevCodex);
                else PlayerPrefs.DeleteKey(SwordCodexStore.PrefsKey);
                if (hadMigFlag) PlayerPrefs.SetInt(SwordCodexStore.MerchantValueMigratedKey, prevMigFlag);
                else PlayerPrefs.DeleteKey(SwordCodexStore.MerchantValueMigratedKey);
                PlayerPrefs.Save();
            }

            // --- 4. ResolveProbeOutPath & zero /workspace hard-codes ---
            string resolved = WorkshopGameplayProbe.ResolveProbeOutPath("sub_check");
            check(!string.IsNullOrEmpty(resolved) && resolved.EndsWith("sub_check"),
                $"ResolveProbeOutPath returns valid path ({resolved})");
            string editorDir = Path.Combine(Application.dataPath, "_Project", "Scripts", "Editor");
            string wgpText = File.ReadAllText(Path.Combine(editorDir, "WorkshopGameplayProbe.cs"));
            string wsvText = File.ReadAllText(Path.Combine(editorDir, "WorkshopScreenshotVerifier.cs"));
            check(!wgpText.Contains("/workspace") && !wsvText.Contains("/workspace"),
                "Zero hard-coded /workspace paths in WorkshopGameplayProbe.cs and WorkshopScreenshotVerifier.cs");
        }

        private static void CheckWebglCompile(Action<bool, string> check)
        {
            var opts = new ScriptCompilationSettings
            {
                target = BuildTarget.WebGL,
                group = BuildTargetGroup.WebGL,
                extraScriptingDefines = new[] { "WEIXINMINIGAME" }
            };
            string tempOut = Path.Combine(Path.GetTempPath(), "forgetax_webgl_compile_savemig_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempOut);
            try
            {
                var res = PlayerBuildInterface.CompilePlayerScripts(opts, tempOut);
                bool ok = res.assemblies != null && res.assemblies.Count > 0;
                check(ok, $"WebGL+WEIXINMINIGAME player script compile succeeded (assemblies={(res.assemblies != null ? res.assemblies.Count : 0)})");
            }
            finally
            {
                try { Directory.Delete(tempOut, true); } catch { }
            }
        }

        private static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }
            return null;
        }
    }
}
