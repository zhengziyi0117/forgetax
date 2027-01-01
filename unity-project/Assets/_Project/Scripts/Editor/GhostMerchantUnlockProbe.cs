#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.Editor
{
    public static class GhostMerchantUnlockProbe
    {
        private static readonly string[] Ids = {
            "dragon_scale", "regret_clock", "cool_stardust", "basic_iron_sword", "merchant_sword",
            "ticket_damage", "ticket_hold", "ticket_success", "ticket_great", "credit_stand"
        };
        // Independent expected values from the original merchant data.
        private static readonly int[] Days = { 3, 3, 6, 3, 3, 6, 6, 6, 6, 18 };
        private const int SeedCount = 100;

        private static int _pass, _fail;
        private static readonly List<string> Lines = new List<string>();

        private static void Check(bool ok, string message)
        {
            if (ok) _pass++; else _fail++;
            string line = (ok ? "[PASS] " : "[FAIL] ") + message;
            Lines.Add(line);
            if (ok) Debug.Log("[GhostUnlockProbe] " + line);
            else Debug.LogError("[GhostUnlockProbe] " + line);
        }

        private static int Expected(string id)
        {
            int i = Array.IndexOf(Ids, id);
            return i < 0 ? int.MaxValue : Days[i];
        }

        private static string Signature(ForgeEngine e)
        {
            var sb = new StringBuilder();
            var g = e.State.GhostMerchant;
            sb.Append(e.State.Day).Append(':').Append(g.Active ? '1' : '0').Append(':');
            sb.Append(string.Join(",", g.Offers.ToArray())).Append('|');
            foreach (string id in g.Offers)
            {
                int n;
                g.Stock.TryGetValue(id, out n);
                sb.Append(id).Append('=').Append(n).Append(',');
            }
            return sb.ToString();
        }

        private static ForgeEngine AtDay(int seed, int day, bool ledger, MethodInfo advance)
        {
            var e = new ForgeEngine(new SystemRng(seed));
            e.StartNewRun();
            e.State.Relics.Clear();
            if (ledger) e.State.Relics.Add("wandering_ghosts_ledger");
            for (int d = 2; d <= day; d++)
            {
                if (d > 24)
                {
                    e.State.DragonDefeated = true;
                    e.State.EndlessMode = true;
                }
                advance.Invoke(e, null);
            }
            return e;
        }

        [MenuItem("ForgeTax/Verify/Ghost Merchant Unlock Days")]
        public static void RunStandaloneCli()
        {
            _pass = _fail = 0;
            Lines.Clear();
            string outDir = WorkshopGameplayProbe.ResolveProbeOutDir();
            Directory.CreateDirectory(outDir);

            var advance = typeof(ForgeEngine).GetMethod("AdvanceToNextDay", BindingFlags.Instance | BindingFlags.NonPublic);
            if (advance == null) throw new Exception("ForgeEngine.AdvanceToNextDay not found");

            var csv = new StringBuilder();
            csv.AppendLine("day,seed,display_slots,active,offers,stock");

            Check(ForgeData.GhostItems.Length == Ids.Length, "merchant pool contains exactly " + Ids.Length + " original items");
            for (int i = 0; i < Ids.Length; i++)
            {
                GhostItemDef def = ForgeData.GetGhostItem(Ids[i]);
                Check(def != null && def.UnlockDay == Days[i],
                    Ids[i] + " unlock day expected=" + Days[i] + " actual=" + (def == null ? "missing" : def.UnlockDay.ToString()));
            }

            var counts = new int[31, 10];
            var first = new int[10];
            var onAndLater = new int[10];
            var later = new int[10];
            int samples = 0;
            var families = new HashSet<SwordFamily>();
            var familyFirst = new Dictionary<SwordFamily, int>();

            for (int mode = 0; mode < 2; mode++)
            {
                bool ledger = mode == 1;
                int[] early = new int[10];
                var errors = new List<string>();
                bool scheduleOk = true, deterministicOk = true, stockOk = true, saveOk = true;

                for (int seed = 1; seed <= SeedCount; seed++)
                {
                    var e = AtDay(seed, 1, ledger, advance);
                    var twin = AtDay(seed, 1, ledger, advance);
                    for (int day = 1; day <= 30; day++)
                    {
                        if (day > 1)
                        {
                            if (day > 24)
                            {
                                e.State.DragonDefeated = twin.State.DragonDefeated = true;
                                e.State.EndlessMode = twin.State.EndlessMode = true;
                            }
                            advance.Invoke(e, null);
                            advance.Invoke(twin, null);
                        }
                        samples++;
                        var g = e.State.GhostMerchant;
                        bool visit = day >= 3 && day % 3 == 0;
                        if (e.State.Day != day || g.Active != visit || (!visit && (g.Offers.Count != 0 || g.Stock.Count != 0)))
                        {
                            scheduleOk = false;
                            if (errors.Count < 20) errors.Add("schedule seed=" + seed + " day=" + day + " " + Signature(e));
                        }

                        string sig = Signature(e);
                        if (sig != Signature(twin)) deterministicOk = false;

                        var stockParts = new List<string>();
                        foreach (var kv in g.Stock) stockParts.Add(kv.Key + "=" + kv.Value);
                        stockParts.Sort(StringComparer.Ordinal);
                        csv.Append(day).Append(',').Append(seed).Append(',').Append(ledger ? 6 : 4).Append(',')
                           .Append(g.Active ? 1 : 0).Append(',').Append(string.Join("|", g.Offers.ToArray())).Append(',')
                           .Append(string.Join("|", stockParts.ToArray())).AppendLine();

                        var seen = new HashSet<string>();
                        foreach (string id in g.Offers)
                        {
                            int idx = Array.IndexOf(Ids, id);
                            if (idx < 0)
                            {
                                errors.Add("unknown item " + id + " seed=" + seed + " day=" + day);
                                continue;
                            }
                            counts[day, idx]++;
                            if (first[idx] == 0 || day < first[idx]) first[idx] = day;
                            if (day < Days[idx])
                            {
                                early[idx]++;
                                if (errors.Count < 20) errors.Add("early " + id + " seed=" + seed + " day=" + day);
                            }
                            else
                            {
                                onAndLater[idx]++;
                                if (day > Days[idx]) later[idx]++;
                            }
                            int n;
                            if (!seen.Add(id) || !g.Stock.TryGetValue(id, out n) || n <= 0) stockOk = false;
                        }
                        foreach (var kv in g.Stock)
                        {
                            if (!g.Offers.Contains(kv.Key) || day < Expected(kv.Key)) stockOk = false;
                        }

                        if (day == 3 && (!g.Offers.Contains("dragon_scale") || !g.Offers.Contains("regret_clock")))
                        {
                            scheduleOk = false;
                            if (errors.Count < 20) errors.Add("day 3 missing guaranteed scale or clock seed=" + seed);
                        }

                        if (seed <= 5 && visit)
                        {
                            var loaded = new ForgeEngine(new SystemRng(seed));
                            if (!loaded.LoadFromJson(e.SaveToJson()) || Signature(loaded) != sig) saveOk = false;

                            if (g.Offers.Contains("merchant_sword"))
                            {
                                loaded.State.Gold = 1000000000000L;
                                int before = loaded.State.Swords.Count;
                                if (loaded.BuyGhostItemById("merchant_sword").Ok && loaded.State.Swords.Count > before)
                                {
                                    SwordFamily fam = loaded.State.Swords[before].Family;
                                    families.Add(fam);
                                    if (!familyFirst.ContainsKey(fam) || day < familyFirst[fam]) familyFirst[fam] = day;
                                }
                            }
                        }
                    }
                }

                string modeName = ledger ? "6-slot ledger" : "4-slot normal";
                foreach (string err in errors) Lines.Add("[INFO] " + modeName + " " + err);
                for (int i = 0; i < Ids.Length; i++)
                    Check(early[i] == 0, modeName + ": " + Ids[i] + " never offered before day " + Days[i] + " (early=" + early[i] + ")");
                Check(errors.Count == 0, modeName + ": no early or unknown offers");
                Check(scheduleOk, modeName + ": merchant visits only days 3, 6, ... 30; day 3 guarantees scale and clock");
                Check(stockOk, modeName + ": offers and stock agree, no duplicates");
                Check(deterministicOk, modeName + ": repeated seeds produce identical offers");
                Check(saveOk, modeName + ": valid merchant offers survive save/load");
            }

            for (int i = 0; i < Ids.Length; i++)
            {
                Check(counts[Days[i], i] > 0, Ids[i] + " appears on its unlock day " + Days[i] + " (count=" + counts[Days[i], i] + ")");
                Check(later[i] > 0, Ids[i] + " appears after its unlock day " + Days[i] + " (count=" + later[i] + ")");
            }

            // Additional deterministic samples for the three merchant sword lines on the first visit.
            for (int seed = 1; seed <= SeedCount; seed++)
            {
                var e = AtDay(seed, 3, false, advance);
                e.State.Gold = 1000000000000L;
                int before = e.State.Swords.Count;
                if (e.State.GhostMerchant.Offers.Contains("merchant_sword") && e.BuyGhostItemById("merchant_sword").Ok
                    && e.State.Swords.Count > before)
                {
                    SwordFamily fam = e.State.Swords[before].Family;
                    families.Add(fam);
                    if (!familyFirst.ContainsKey(fam) || familyFirst[fam] > 3) familyFirst[fam] = 3;
                }
            }
            foreach (SwordFamily fam in new[] { SwordFamily.WorldTree, SwordFamily.Fishblade, SwordFamily.Funerary })
            {
                Check(families.Contains(fam) && familyFirst[fam] == 3,
                    "merchant sword line " + fam + " available from day 3 (first=" + (familyFirst.ContainsKey(fam) ? familyFirst[fam].ToString() : "none") + ")");
            }

            // Injected or restored early stock must neither be purchasable nor survive loading.
            var injected = AtDay(7, 3, false, advance);
            injected.State.Items["cool_stardust"] = 1;
            injected.State.Gold = 1000000000000L;
            var injected2 = AtDay(7, 3, false, advance);
            injected2.State.Items["cool_stardust"] = 1;
            bool purchasesBlocked = true;
            for (int i = 0; i < Ids.Length; i++)
            {
                if (Days[i] <= 3) continue;
                if (!injected.State.GhostMerchant.Offers.Contains(Ids[i])) injected.State.GhostMerchant.Offers.Add(Ids[i]);
                injected.State.GhostMerchant.Stock[Ids[i]] = 1;
                if (!injected2.State.GhostMerchant.Offers.Contains(Ids[i])) injected2.State.GhostMerchant.Offers.Add(Ids[i]);
                injected2.State.GhostMerchant.Stock[Ids[i]] = 1;
                long gold = injected.State.Gold;
                if (injected.BuyGhostItemById(Ids[i]).Ok || injected.State.Gold != gold || injected.State.GhostMerchant.Stock[Ids[i]] != 1)
                    purchasesBlocked = false;
            }
            Check(purchasesBlocked, "purchasing locked merchant items on day 3 is rejected without changing gold or stock");
            var restored = new ForgeEngine(new SystemRng(7));
            bool loadOk = restored.LoadFromJson(injected2.SaveToJson());
            if (loadOk)
            {
                foreach (string id in restored.State.GhostMerchant.Offers) if (Expected(id) > 3) loadOk = false;
                foreach (string id in restored.State.GhostMerchant.Stock.Keys) if (Expected(id) > 3) loadOk = false;
                int owned;
                if (!restored.State.Items.TryGetValue("cool_stardust", out owned) || owned != 1) loadOk = false;
                foreach (string id in new[] { "dragon_scale", "regret_clock", "basic_iron_sword", "merchant_sword" })
                    if (!restored.State.GhostMerchant.Offers.Contains(id)) loadOk = false;
            }
            Check(loadOk, "loading day 3 removes locked merchant stock, preserves unlocked offers and purchased inventory");

            // The audit observed the premature name on the world-space sign. That sign is owned by U-08.
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/WorkshopMain.unity", OpenSceneMode.Single);
            var e3 = AtDay(1, 3, false, advance);
            int signs = 0;
            bool signOk = true;
            foreach (var vending in UnityEngine.Object.FindObjectsOfType<VendingMachineStation>(true))
            {
                if (vending.ghostCornerStatusText == null) continue;
                signs++;
                vending.Refresh(e3);
                string text = vending.ghostCornerStatusText.text;
                for (int i = 0; i < Ids.Length; i++)
                {
                    GhostItemDef def = ForgeData.GetGhostItem(Ids[i]);
                    if (def != null && Days[i] > 3 && !string.IsNullOrEmpty(text) && text.Contains(def.Name))
                        signOk = false;
                }
                Lines.Add("[INFO] day 3 sign: " + (text ?? "").Replace("\n", " "));
            }
            if (signs > 0)
                Check(signOk, "[KNOWN → U-08] day 3 merchant sign should not list items before their unlock day");

            Lines.Add("[INFO] samples=" + samples + " seeds=" + SeedCount + " modes=2 days=1..30");
            for (int i = 0; i < Ids.Length; i++)
                Lines.Add("[INFO] " + Ids[i] + " first seen day=" + first[i] + " eligible appearances=" + onAndLater[i]);

            var summary = new StringBuilder();
            summary.Append("day");
            foreach (string id in Ids) summary.Append(',').Append(id);
            summary.AppendLine();
            for (int day = 1; day <= 30; day++)
            {
                summary.Append(day);
                for (int i = 0; i < Ids.Length; i++) summary.Append(',').Append(counts[day, i]);
                summary.AppendLine();
            }
            File.WriteAllText(Path.Combine(outDir, "merchant_offers.csv"), csv.ToString());
            File.WriteAllText(Path.Combine(outDir, "merchant_offers_by_day.csv"), summary.ToString());

            string result = "[Ghost Merchant Unlock Probe] SUMMARY: " + _pass + " passed, " + _fail + " failed";
            Lines.Add(result);
            File.WriteAllLines(Path.Combine(outDir, "merchant_unlock_probe.log"), Lines.ToArray());
            Debug.Log(result);
            if (_fail > 0) throw new Exception(result);
        }
    }
}
#endif
