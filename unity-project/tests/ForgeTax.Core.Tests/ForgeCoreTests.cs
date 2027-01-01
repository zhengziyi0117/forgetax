using System;
using System.Collections.Generic;
using System.Reflection;
using ForgeTax.Core;

namespace ForgeTax.Core.Tests
{
    public static class Program
    {
        private static int _passed;
        private static int _failed;

        private static void Check(bool cond, string name)
        {
            if (cond)
            {
                _passed++;
            }
            else
            {
                _failed++;
                Console.Error.WriteLine("[FAIL] " + name);
            }
        }

        private static bool HasCjk(string t)
        {
            if (string.IsNullOrEmpty(t)) return false;
            for (int i = 0; i < t.Length; i++)
            {
                if (t[i] >= '\u4e00' && t[i] <= '\u9fff') return true;
            }
            return false;
        }

        private static ForgeEngine MakeEngine(int seed = 42)
        {
            var eng = new ForgeEngine(new SystemRng(seed));
            eng.StartNewRun();
            if (eng.State.StarterRelicChoices.Count > 0)
            {
                eng.SelectStarterRelic(eng.State.StarterRelicChoices[0]);
            }
            eng.State.Relics.Clear();
            return eng;
        }

        public static int Main()
        {
            // 1. Verify exact 31-row 1000-ticket table (+0..+30)
            Check(ForgeData.BaseTicketTable.Length == 31, "31-row ticket table");
            for (int lv = 0; lv <= 30; lv++)
            {
                var row = ForgeData.GetBaseTickets(lv);
                Check(row.Total == 1000, "Row +" + lv + " sums to 1000");
            }
            Check(ForgeData.GetBaseTickets(0).Destroy == 0, "+0 destroy is 0%");
            Check(ForgeData.GetBaseTickets(12).Destroy == 505, "+12 destroy is 50.5%");
            Check(ForgeData.GetBaseTickets(30).Destroy == 720, "+30 destroy is 72.0%");

            // 2. Verify 24-day tribute curve & 83 relics (81 original + 2 duplication)
            Check(ForgeData.DailyTributes.Length == 24, "24-day tribute table");
            Check(ForgeData.GetTributeTarget(1) == 1800, "Day 1 tribute = 1,800");
            Check(ForgeData.GetTributeTarget(8) == 13200, "Day 8 tribute = 13,200");
            Check(ForgeData.GetTributeTarget(16) == 400000, "Day 16 tribute = 400,000");
            Check(ForgeData.GetTributeTarget(24) == 4000000, "Day 24 tribute = 4,000,000");
            Check(ForgeData.Relics.Length == 81, "81 original relics (custom duplication removed for 1:1)");
            int origCount = 0;
            foreach (var r in ForgeData.Relics) if (r.IsOriginal) origCount++;
            Check(origCount == 81, "Exactly 81 original Steam ForgeTax relics");

            // 3. Sword Value & Great Success x2.5 stacking
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                Check(eng.GetSwordValue(sw) == 320, "+0 sword value = 320 G");
                var r1 = eng.StrikeSword(forcedRoll: 999); // Great Success
                Check(r1.Ok && r1.Outcome == StrikeOutcome.GreatSuccess, "Great Success triggers");
                Check(sw.Level == 2, "Great Success gives +2 levels");
                Check(eng.GetSwordValue(sw) == 800, "+2 Great sword value = prior ×2.5 = 800 G (GreatMult *= 2.5/2.25)");
                var r2 = eng.StrikeSword(forcedRoll: 999); Check(r2.Ok && r2.Outcome == StrikeOutcome.GreatSuccess, "2nd Great Success triggers");
                Check(sw.Level == 4 && Math.Abs(sw.GreatMult - (2.5/2.25)*(2.5/2.25)) < 0.001, "Great Success excess stacks (2.5/2.25)^2");
            }

            // 4. Furnace Preheating (only on unhammered +0 sword, 3 shatter-immune strikes)
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                Check(eng.PreheatSword().Ok, "Preheat succeeds on unhammered +0 sword");
                Check(sw.PreheatLeft == 3, "Preheat gives 3 shatter-immune strikes");
                sw.Level = 12;
                Check(eng.GetEffectiveTickets(sw).Destroy == 0, "0% destroy while Preheated");
                eng.StrikeSword(forcedRoll: 500);
                eng.StrikeSword(forcedRoll: 500);
                eng.StrikeSword(forcedRoll: 500);
                Check(sw.PreheatLeft == 0 && eng.GetEffectiveTickets(sw).Destroy > 0, "Preheat expires after 3 strikes");
                Check(!eng.PreheatSword().Ok, "Cannot preheat already hammered sword");
            }

            // 5. 10-strike Frenzy (入神) 4s 0% shatter
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                sw.FrenzyPips = 10;
                sw.Level = 15;
                var r = eng.StrikeSword(forcedRoll: 500);
                Check(r.FrenzyJustStarted && eng.IsFrenzyActiveOn(sw), "10 pips triggers Frenzy");
                Check(eng.GetEffectiveTickets(sw).Destroy == 0, "0% shatter during Frenzy");
                Check(Math.Abs(eng.State.Frenzy.Duration - 4.0f) < 0.01f, "Frenzy lasts 4.0 seconds");
                Check(eng.TickFrenzy(4.1f) && !eng.IsFrenzyActiveOn(sw), "Frenzy ends after 4s");
            }

            // 6. Test ALL 24 ORIGINAL RELICS + 2 DUPLICATION RELICS (26/26)
            // 6.1 patched_apron (补过的围裙): +300G flat value on damage
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("patched_apron");
                var sw = eng.GetSelectedSword();
                eng.StrikeSword(forcedRoll: 10); // +0 Damage (0..142)
                Check(eng.GetSwordValue(sw) == 620, "Relic 1 patched_apron: +300G on damage (320->620)");
            }
            // 6.2 cracked_splice (开裂的接合片): -15% relative destroy per damage stack (max 4 = -60%)
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                sw.Level = 10; // base destroy 467
                int baseD = eng.GetEffectiveTickets(sw).Destroy;
                eng.State.Relics.Add("cracked_splice");
                sw.DamageStacks = 4;
                int redD = eng.GetEffectiveTickets(sw).Destroy;
                Check(redD == (int)Math.Round(baseD * 0.40), "Relic 2 cracked_splice: 4 stacks = -60% relative destroy");
            }
            // 6.3 unbroken_oath (不屈誓言): 70% chance on damage -> +1 level
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("unbroken_oath");
                var sw = eng.GetSelectedSword();
                sw.Level = 2;
                eng.StrikeSword(forcedRoll: 70, forcedOathRoll: 0.20); // Damage roll (59..192)
                Check(sw.Level == 2, "Relic 3 unbroken_oath: Damage keeps level (wins the lost level back, net 0)");
            }
            // 6.4 cracked_crown (裂冠): 50% of lost-level value refunded on damage
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("cracked_crown");
                var sw = eng.GetSelectedSword();
                sw.Level = 2; // 720 G -> loses to +1 (480 G), diff 240 -> +120 flat -> 600 G
                eng.StrikeSword(forcedRoll: 70);
                Check(sw.Level == 1 && eng.GetSwordValue(sw) == 600, "Relic 4 cracked_crown: refunds 50% lost value");
            }
            // 6.5 defeated_kings_seal (败王玉玺): damage stores +1 great level; >=10 gives +4 Great tickets; clears on Great
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("defeated_kings_seal");
                var sw = eng.GetSelectedSword();
                int baseGreat = eng.GetEffectiveTickets(sw).GreatSuccess;
                sw.StoredGreatLevels = 10;
                Check(eng.GetEffectiveTickets(sw).GreatSuccess > baseGreat, "Relic 5 defeated_kings_seal: >=10 stored boosts Great tickets");
                eng.StrikeSword(forcedRoll: 999);
                Check(sw.Level == 12 && sw.StoredGreatLevels == 0, "Relic 5 defeated_kings_seal: releases +10 stored levels on Great & resets");
            }
            // 6.6 abyssal_pearl (深海之珠): Damage +4, Success -4 deck tickets
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                var before = eng.GetEffectiveTickets(sw);
                eng.State.Relics.Add("abyssal_pearl");
                var after = eng.GetEffectiveTickets(sw);
                Check(after.Damage > before.Damage && after.Success < before.Success && after.Total == 1000, "Relic 6 abyssal_pearl: Damage+4 / Success-4");
            }
            // 6.7 black_knot (黑色绳结): -15% relative destroy
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                sw.Level = 10; // 467
                eng.State.Relics.Add("black_knot");
                Check(eng.GetEffectiveTickets(sw).Destroy == (int)Math.Round(467 * 0.85), "Relic 7 black_knot: -15% relative destroy");
            }
            // 6.8 iron_comb (铁梳): base destroy -1 deck ticket (~48)
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                sw.Level = 10; // 467 -> 419
                eng.State.Relics.Add("iron_comb");
                Check(eng.GetEffectiveTickets(sw).Destroy < 467 && eng.GetEffectiveTickets(sw).Destroy > 400, "Relic 8 iron_comb: -1 break ticket dilutes destroy below base 467");
            }
            // 6.9 wirebound_scabbard (铁丝缠鞘): daily first destroy -> damage
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("wirebound_scabbard");
                var sw = eng.GetSelectedSword();
                sw.Level = 5;
                var r = eng.StrikeSword(forcedRoll: 0, skipRescuePrompt: true);
                Check(r.Outcome == StrikeOutcome.Damage && eng.State.WireSheathUsedToday, "Relic 9 wirebound_scabbard: daily 1st destroy -> damage");
            }
            // 6.10 phoenix_ash (凤凰之灰): once per sword cancel destroy, level unchanged, value -30%
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("phoenix_ash");
                var sw = eng.GetSelectedSword();
                sw.Level = 5;
                long before = eng.GetSwordValue(sw);
                var r = eng.StrikeSword(forcedRoll: 0, skipRescuePrompt: true);
                Check(r.Outcome == StrikeOutcome.Maintain && sw.Level == 5 && sw.PhoenixAshUsed && eng.GetSwordValue(sw) == (long)Math.Round(before * 0.7), "Relic 10 phoenix_ash: cancels destroy with -30% value");
            }
            // 6.11 unyielding_cornerstone (不倒基石): per-sword 1st destroy -> damage
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("unyielding_cornerstone");
                var sw = eng.GetSelectedSword();
                sw.Level = 5;
                var r = eng.StrikeSword(forcedRoll: 0, skipRescuePrompt: true);
                Check(r.Outcome == StrikeOutcome.Damage && sw.UnyieldingUsed, "Relic 11 unyielding_cornerstone: per-sword 1st destroy -> damage");
            }
            // 6.12 giants_spine (巨人脊骨): 3 non-protection damages -> 1 shield (max 1); protection damage does not charge
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("giants_spine");
                var sw = eng.GetSelectedSword();
                eng.StrikeSword(forcedRoll: 10);
                eng.StrikeSword(forcedRoll: 10);
                eng.StrikeSword(forcedRoll: 10);
                Check(eng.State.GiantSpineShields == 1 && eng.State.GiantSpineCharge == 0, "Relic 12 giants_spine: 3 damages -> 1 shield");
                sw.Level = 5;
                var r = eng.StrikeSword(forcedRoll: 0, skipRescuePrompt: true);
                Check(r.Outcome == StrikeOutcome.Damage && eng.State.GiantSpineShields == 0 && eng.State.GiantSpineCharge == 0, "Relic 12 giants_spine: shield converts destroy -> damage without charging");
            }
            // 6.13 undertakers_chalice (送葬人的圣杯): 30% peak value as tribute on shatter
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("undertakers_chalice");
                var sw = eng.GetSelectedSword();
                sw.Level = 5;
                sw.PeakValue = eng.GetSwordValue(sw);
                var r = eng.StrikeSword(forcedRoll: 0, skipRescuePrompt: true);
                Check(r.Outcome == StrikeOutcome.Destroy && eng.State.ChaliceTributeToday == (long)Math.Round(sw.PeakValue * 0.30), "Relic 13 undertakers_chalice: 30% peak value tribute");
            }
            // 6.14 & 6.15 broken_holy_sword + dawn_scabbard fusion (30%+40% = 70% level & 3+4 = 7 pips)
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("broken_holy_sword");
                eng.State.Relics.Add("dawn_scabbard");
                Check(eng.HasFusedDawnSword(), "Relic 14+15 fusion detected: 重获黎明的圣剑");
                var sw = eng.GetSelectedSword();
                sw.Level = 10;
                eng.StrikeSword(forcedRoll: 0, skipRescuePrompt: true);
                var nextSw = eng.GetSelectedSword();
                Check(nextSw.Level == 7 && nextSw.FrenzyPips == 7, "Relic 14+15 broken_holy_sword + dawn_scabbard: inherits 70% level (+7) & 7 pips");
            }
            // 6.16 hungry_molar (饥饿臼齿): +4 shatter -> next +0 sword gets lifetime +6 Success tickets
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("hungry_molar");
                var sw = eng.GetSelectedSword();
                sw.Level = 4;
                eng.StrikeSword(forcedRoll: 0, skipRescuePrompt: true);
                var nextSw = eng.GetSelectedSword();
                Check(nextSw.HungryMolarBuff, "Relic 16 hungry_molar: +4 shatter buffs next +0 sword");
                Check(eng.GetEffectiveTickets(nextSw).Success > ForgeData.GetBaseTickets(0).Success, "Relic 16 hungry_molar: increases Success tickets");
            }
            // 6.17 double_knot (双重绳结): every 2nd consecutive Success/Great -> x1.15 value
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("double_knot");
                var sw = eng.GetSelectedSword();
                eng.StrikeSword(forcedRoll: 600); // Success #1
                Check(Math.Abs(sw.ValueMult - 1.0) < 0.001, "Relic 17 double_knot: 1st success no mult yet");
                eng.StrikeSword(forcedRoll: 600); // Success #2
                Check(Math.Abs(sw.ValueMult - 1.15) < 0.001, "Relic 17 double_knot: 2nd consecutive success -> x1.15");
            }
            // 6.18 ember_locket (余烬吊坠): first strike on sword grants +3 Frenzy pips
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("ember_locket");
                var sw = eng.GetSelectedSword();
                eng.StrikeSword(forcedRoll: 600);
                Check(sw.FrenzyPips == 3, "Relic 18 ember_locket: 1st strike grants 3 Frenzy pips");
            }
            // 6.19 glass_hourglass (玻璃沙漏): Frenzy Great Success gives +5 levels
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("glass_hourglass");
                var sw = eng.GetSelectedSword();
                sw.FrenzyPips = 10;
                eng.StrikeSword(forcedRoll: 999); // triggers Frenzy + Great
                Check(sw.Level == 5, "Relic 19 glass_hourglass: Frenzy Great gives +5 levels");
            }
            // 6.20 perfect_mana_core (完美魔力核): Frenzy +10 Great deck tickets
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("perfect_mana_core");
                var sw = eng.GetSelectedSword();
                sw.FrenzyPips = 10;
                eng.StrikeSword(forcedRoll: 500); // enter Frenzy
                Check(eng.GetEffectiveTickets(sw).GreatSuccess > ForgeData.ZeroShatterTickets.GreatSuccess + 200, "Relic 20 perfect_mana_core: massive Great boost in Frenzy");
            }
            // 6.21 bell_collar (铃铛项圈): Frenzy every strike x1.05 value
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("bell_collar");
                var sw = eng.GetSelectedSword();
                sw.FrenzyPips = 10;
                eng.StrikeSword(forcedRoll: 200); // enter Frenzy + Maintain
                Check(Math.Abs(sw.ValueMult - 1.05) < 0.001, "Relic 21 bell_collar: Frenzy strike multiplies value by 1.05");
            }
            // 6.22 seal_of_twins (双生印): 2% clone on surviving strike
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("seal_of_twins");
                int before = eng.State.Swords.Count;
                var r = eng.StrikeSword(forcedRoll: 600, forcedTwinRoll: 0.01);
                Check(r.Duplicated && eng.State.Swords.Count == before + 1, "Relic 22 seal_of_twins: clones sword on 2% roll");
            }
            // 6.23 bent_nail (弯钉): Success +4 deck tickets
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                int before = eng.GetEffectiveTickets(sw).Success;
                eng.State.Relics.Add("bent_nail");
                Check(eng.GetEffectiveTickets(sw).Success > before, "Relic 23 bent_nail: boosts Success tickets");
            }
            // 6.24 golden_nail (金钉): Great +2 deck tickets
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                int before = eng.GetEffectiveTickets(sw).GreatSuccess;
                eng.State.Relics.Add("golden_nail");
                Check(eng.GetEffectiveTickets(sw).GreatSuccess > before, "Relic 24 golden_nail: boosts Great tickets");
            }
            // 6.25 twin_mold removed (non-original)
            // 6.26 mirror_anvil removed for 1:1
            {
                Check(ForgeData.GetRelic("mirror_anvil") == null, "mirror_anvil not in 1:1 relic table");
            }

            // 7. Sword-as-Currency Vending Machine + Ghost Merchant + Regret Clock + Day 24 Boss + Endless + Save/Load
            {
                var eng = MakeEngine();
                int swCount = eng.State.Swords.Count;
                Check(eng.InsertSwordToVendingMachine().Ok && eng.State.VendingSwordCoins == 1 && eng.State.Swords.Count == swCount - 1, "Vending machine consumes physical sword for 1 sword coin");

                // Regret Clock undo
                eng.State.Items["regret_clock"] = 1;
                var sw = eng.GetSelectedSword();
                sw.Level = 5;
                eng.StrikeSword(forcedRoll: 0, skipRescuePrompt: true);
                Check(eng.UseRegretClock().Ok && eng.GetSelectedSword().Level == 5, "Regret Clock undoes shatter");

                // Day 3 Ghost Merchant + Tribute Bell
                eng.State.Day = 2;
                eng.GetSelectedSword().Level = 8;
                eng.SubmitSwordToTribute(eng.GetSelectedSword().Id, true);
                var bell = eng.RingTributeBell();
                Check(bell.Ok && bell.Passed && eng.State.Day == 3 && bell.GhostArrived, "Day 3 Ghost Merchant arrives");

                // Day 24 Dragon Boss & Endless Mode
                eng.State.Day = 24;
                eng.State.Swords.Clear();
                var tributeSword = eng.SpawnNewSword(24); tributeSword.GreatMult = 6.25;
                eng.SubmitSwordToTribute(tributeSword.Id, true);
                var bossSword = eng.SpawnNewSword(30); bossSword.GreatMult = 2.5;
                var b24 = eng.RingTributeBell();
                Check(b24.Ok && b24.BossStarted && eng.State.Boss.Active, "Day 24 tribute triggers Dragon Boss Finale");
                var atk = eng.AttackDragonBoss(useUltimate: true);
                Check(atk.Ok && atk.UsedUltimate && atk.Damage > 0, "+30 sword unleashes Ultimate skill on Dragon Boss");
                eng.State.Boss.Hp = 10;
                var kill = eng.AttackDragonBoss();
                Check(kill.Ok && kill.Victory && eng.State.DragonDefeated, "Defeating Dragon Boss marks Victory");
                Check(eng.StartEndlessMode().Ok && eng.State.EndlessMode && eng.State.Day == 25, "Endless Mode starts cleanly on Day 25");

                // JSON Save & Load roundtrip
                string json = eng.SaveToJson();
                var eng2 = new ForgeEngine(new SystemRng(99));
                Check(eng2.LoadFromJson(json) && eng2.State.Day == 25 && eng2.State.EndlessMode, "JSON Save/Load roundtrip preserves state");
            }


            // ---- Sword forms 1:1 table ----
            Check(SwordForms.FormCount == 78, "78 sword forms");
            Check(SwordForms.Get("coffin_lid_greatsword") != null, "coffin lid form exists");
            Check(SwordForms.Get("coffin_lid_greatsword").NameZh == "棺盖巨剑", "coffin lid ZH verified");
            Check(SwordForms.Get("coral_altar_blade").NameZh == "珊瑚祭坛剑", "coral altar ZH");
            Check(SwordForms.Get("excalibur").AppearanceId == 17, "excalibur appearance id");

            var fBasic = SwordForms.Resolve(5, SwordFamily.Basic, SwordSource.Delivered, DeliveryLane.CitadelHoly, 0);
            Check(fBasic.Id == "refined_sword", "peak+5 -> refined");
            var fDoor = SwordForms.Resolve(12, SwordFamily.LaneCitadelHoly, SwordSource.Delivered, DeliveryLane.CitadelHoly, 0);
            Check(fDoor.Id == "portable_iron_door", "lane citadel +12 -> portable iron door");
            var fCit = SwordForms.Resolve(15, SwordFamily.Citadel, SwordSource.Delivered, DeliveryLane.CitadelHoly, 0);
            Check(fCit.Family == SwordFamily.Citadel, "citadel family at +15");
            var fHoly = SwordForms.Resolve(30, SwordFamily.Holy, SwordSource.Delivered, DeliveryLane.CitadelHoly, 1);
            Check(fHoly.Id == "excalibur", "+30 holy -> excalibur");
            var fFish = SwordForms.Resolve(21, SwordFamily.Fishblade, SwordSource.Merchant, DeliveryLane.None, 0);
            Check(fFish.Id == "coral_altar_blade", "merchant fish +21 -> coral altar");
            var fFun = SwordForms.Resolve(12, SwordFamily.Funerary, SwordSource.Merchant, DeliveryLane.None, 0);
            Check(fFun.Id == "coffin_lid_greatsword", "merchant funerary +12 -> coffin lid");

            {
                var engLane = MakeEngine(99);
                var lanes = new System.Collections.Generic.HashSet<DeliveryLane>();
                foreach (var sw in engLane.State.Swords) lanes.Add(sw.Lane);
                Check(lanes.Count == 3, "morning delivery covers 3 lanes");
                Check(engLane.State.Swords.TrueForAll(s => s.Source == SwordSource.Delivered), "morning swords delivered");
                Check(engLane.State.Swords.TrueForAll(s => s.PeakLevel == s.Level), "peak starts at level");
            }

            {
                var engPeak = MakeEngine(7);
                var swp = engPeak.State.Swords[0];
                swp.Level = 12;
                swp.PeakLevel = 12;
                swp.Lane = DeliveryLane.CitadelHoly;
                swp.FamilyBranch = 0;
                swp.Family = SwordFamily.LaneCitadelHoly;
                swp.Level = 10;
                Check(swp.PeakLevel == 12, "peak level retained after damage");
                var form = swp.GetCurrentForm();
                Check(form.Id == "portable_iron_door", "visual still portable iron door after damage");
            }

            int original = 0, extras = 0;
            foreach (var rr in ForgeData.Relics)
            {
                if (rr.IsOriginal) original++; else extras++;
            }
            Check(original == 81, "81 original relics");
            Check(ForgeData.Relics.Length == origCount, "no duplication extras");


            // Starter pool 1:1 (verified 8)
            Check(ForgeData.StarterPoolIds.Length == 8, "Starter pool size 8");
            var v11StarterSet = new HashSet<string>(ForgeData.StarterPoolIds);
            foreach (var id in new[] { "bent_nail", "worn_whetstone", "iron_comb", "black_knot", "golden_nail", "sealing_stone", "undertakers_chalice", "thorn_weight" })
                Check(v11StarterSet.Contains(id), "Starter contains " + id);
            {
                var eng0 = new ForgeEngine(new SystemRng(42));
                eng0.StartNewRun();
                Check(eng0.State.StarterRelicChoices.Count == 3, "Starter deals 3 choices");
                foreach (var c in eng0.State.StarterRelicChoices)
                    Check(v11StarterSet.Contains(c), "Starter choice in pool: " + c);
            }

            // Unlock days
            Check(ForgeData.GetRelic("cracked_crown").UnlockDay == 8, "裂冠 unlock day 8");
            Check(ForgeData.GetRelic("glass_hourglass").UnlockDay == 8, "玻璃沙漏 unlock day 8");
            Check(ForgeData.GetRelic("perfect_mana_core").UnlockDay == 16, "完美魔力核 unlock day 16");

            // worn_whetstone / thorn / sealing present + ticket path runs
            {
                var eng = MakeEngine(7);
                eng.State.Relics.Add("worn_whetstone");
                var sw = eng.GetSelectedSword();
                sw.PreheatLeft = 0;
                var tickets = eng.GetEffectiveTickets(sw);
                Check(tickets.Total == 1000, "worn_whetstone tickets still sum 1000");
            }
            Check(ForgeData.GetRelic("sealing_stone") != null, "sealing_stone present");
            Check(ForgeData.GetRelic("thorn_weight") != null, "thorn_weight present");
            Check(SwordForms.FormCount == 78, "78 sword forms");

            Check(ForgeData.GetRelic("worn_whetstone") != null, "worn_whetstone added");
            Check(ForgeData.GetRelic("worn_whetstone").Name == "磨损的砥石", "worn_whetstone ZH");
            Check(ForgeData.GetRelic("dopamine_syringe") != null, "dopamine_syringe added");
            Check(ForgeData.GetRelic("dawn_restored_holy_sword") != null, "dawn restored fusion relic");
            Check(ForgeData.GetRelic("twin_mold") == null, "twin_mold removed");


            
            // ---- Audit regressions ----
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                sw.Level = 15;
                Check(eng.GetEffectiveTickets(sw).Destroy == 545, "base +15 destroy 545");
                eng.State.Relics.Add("bent_nail");
                double br = eng.GetEffectiveTickets(sw).Destroy / 1000.0;
                Check(br > 0.495 && br < 0.510, "AUDIT bent_nail +15 ~50.1%");
            }
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                sw.Level = 15;
                eng.State.Relics.Add("sickle_and_hammer");
                double br = eng.GetEffectiveTickets(sw).Destroy / 1000.0;
                Check(br > 0.405 && br < 0.420, "AUDIT sickle_and_hammer +15 ~41.2%");
            }
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                sw.Level = 15;
                eng.State.Relics.Add("dopamine_syringe");
                eng.State.Frenzy.Active = true;
                eng.State.Frenzy.SwordId = sw.Id;
                eng.State.Frenzy.TimeLeft = 4f;
                var pr = eng.GetEffectiveTickets(sw);
                Check(pr.Destroy / 1000.0 > 0.91 && pr.Destroy / 1000.0 < 0.94, "AUDIT dopamine frenzy break ~92.6%");
                Check(pr.GreatSuccess / 1000.0 > 0.06 && pr.GreatSuccess / 1000.0 < 0.09, "AUDIT dopamine frenzy great ~7.4%");
            }
            {
                Check(ForgeData.GetTributeTarget(4) == 3350, "AUDIT day4=3350");
                Check(ForgeData.GetTributeTarget(7) == 8700, "AUDIT day7=8700");
                Check(ForgeData.GetTributeTarget(9) == 21000, "AUDIT day9=21000");
                Check(ForgeData.GetTributeTarget(15) == 265000, "AUDIT day15=265000");
                Check(ForgeData.GetTributeTarget(17) == 580000, "AUDIT day17=580000");
                Check(ForgeData.GetTributeTarget(23) == 3150000, "AUDIT day23=3150000");
            }
            {
                var eng = MakeEngine();
                var sw = eng.GetSelectedSword();
                sw.Level = 8;
                Check(eng.GetSwordValue(sw) == 8201, "AUDIT +8=8201");
                var rr = eng.StrikeSword(forcedRoll: 999);
                Check(rr.Ok && rr.Outcome == StrikeOutcome.GreatSuccess, "AUDIT great ok");
                Check(sw.Level == 10, "AUDIT great to +10");
                long v = eng.GetSwordValue(sw);
                Check(v == 20503 || v == 20502 || v == 20500, "AUDIT great value ~20503 got "+v);
            }
            {
                Check(ForgeData.GetBaseTickets(100).Destroy == 820, "AUDIT +100=82%");
                Check(ForgeData.GetBaseTickets(42).Destroy < 800, "AUDIT +42 < 80%");
            }
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("iron_signet");
                Check(eng.GetSwordValue(eng.GetSelectedSword()) == 400, "AUDIT iron_signet 400");
            }
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("two_faced_altar");
                var rr = eng.DiscardTwoFacedAltar();
                Check(rr.Ok && eng.State.PendingTwoFacedForce, "AUDIT two_faced arms");
            }
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("ownerless_crystal_ball");
                eng.State.CrystalBallCharges = 7;
                eng.GetSelectedSword().OnAltar = false;
                var rr = eng.UseCrystalBall();
                Check(rr.Ok && eng.State.CrystalBallCharges == 6, "AUDIT crystal ball use");
            }
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("charcoal_pouch");
                var sw = eng.GetSelectedSword();
                sw.PreheatLeft = 3;
                eng.StrikeSword(forcedRoll: 500);
                Check(sw.BaseValue == 470, "AUDIT charcoal base 470");
            }


            
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("collectors_hook");
                int before = eng.State.VendingSwordCoins;
                var id = eng.State.SelectedSwordId;
                var rr = eng.InsertSwordToVendingMachine(id);
                Check(rr.Ok, "AUDIT collectors insert: "+rr.Message);
                Check(eng.State.VendingSwordCoins == before + 2, "AUDIT collectors_hook first=2 coins got "+eng.State.VendingSwordCoins);
            }


            // ================= relic_hooks round (leftovers after 7e4ca74) =================
            // H1 流浪幽灵的账簿: display slots 4 -> 6 from the NEXT visit
            {
                var eng = MakeEngine();
                eng.State.Day = 2;
                eng.State.Relics.Add("wandering_ghosts_ledger");
                Check(eng.GetGhostMerchantDisplaySlots() == 4, "HOOK ledger: slots stay 4 before next visit");
                eng.State.Day = 3; // simulate arrival handled by day advance below
                eng.State.Day = 2;
                // advance day 2 -> 3 through a passed tribute
                eng.State.Gold = 0;
                foreach (var s in eng.State.Swords) { s.Level = 10; s.OnAltar = true; }
                var bell = eng.RingTributeBell();
                Check(bell.Passed && eng.State.Day == 3 && eng.State.GhostMerchant.Active, "HOOK ledger: day 3 merchant arrived");
                Check(eng.GetGhostMerchantDisplaySlots() == 6, "HOOK ledger: 6 display slots from next visit, got " + eng.GetGhostMerchantDisplaySlots());

                var eng2 = MakeEngine();
                foreach (var s in eng2.State.Swords) { s.Level = 10; s.OnAltar = true; }
                eng2.RingTributeBell();
                foreach (var s in eng2.State.Swords) { s.Level = 10; s.OnAltar = true; }
                eng2.RingTributeBell();
                Check(eng2.State.Day == 3 && eng2.GetGhostMerchantDisplaySlots() == 4, "HOOK no ledger: 4 display slots");
            }

            // H2 裂开的双镜
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("split_twin_mirror");
                eng.State.Relics.Add("inspection_stamp");
                var sw = eng.GetSelectedSword();
                sw.PreheatLeft = 50;
                eng.StrikeSword(forcedRoll: 500);
                Check(sw.FlatBonusValue == 180, "HOOK mirror: 1st success stamp +180, got " + sw.FlatBonusValue);
                eng.StrikeSword(forcedRoll: 500);
                Check(sw.FlatBonusValue == 540, "HOOK mirror: 2nd identical success repeats stamp +180 (180+180+180), got " + sw.FlatBonusValue);
                eng.StrikeSword(forcedRoll: 500);
                Check(sw.FlatBonusValue == 720, "HOOK mirror: 3rd identical does not trigger, got " + sw.FlatBonusValue);
                eng.StrikeSword(forcedRoll: 500);
                Check(sw.FlatBonusValue == 1080, "HOOK mirror: 4th identical triggers again, got " + sw.FlatBonusValue);
                long v1 = eng.GetSwordValue(sw);
                long v2 = eng.GetSwordValue(sw);
                Check(v1 == v2, "HOOK mirror: value read is stable (no getter side effect)");
            }
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("split_twin_mirror");
                var sw = eng.GetSelectedSword();
                sw.PreheatLeft = 50;
                eng.StrikeSword(forcedRoll: 500);
                eng.StrikeSword(forcedRoll: 500);
                Check(sw.FlatBonusValue == 0 && eng.GetSwordValue(sw) == 720, "HOOK mirror: nothing else paid out -> does nothing (no default 15%), val " + eng.GetSwordValue(sw));
            }
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("split_twin_mirror");
                eng.State.Relics.Add("cold_teacup");
                var sw = eng.GetSelectedSword();
                sw.PreheatLeft = 50;
                eng.StrikeSword(forcedRoll: 300); // Maintain
                eng.StrikeSword(forcedRoll: 300); // Maintain
                Check(sw.FlatBonusValue > 0 && Math.Abs(sw.ValueMult - 1.08 * 1.08) < 1e-9, "HOOK mirror: multiplier bonus (cold teacup) repeated as equivalent flat gold, got flat " + sw.FlatBonusValue);
            }
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("split_twin_mirror");
                eng.State.Relics.Add("patched_apron");
                var sw = eng.GetSelectedSword();
                sw.Level = 5; sw.PreheatLeft = 50;
                var r1 = eng.StrikeSword(forcedRoll: 70);
                var r2 = eng.StrikeSword(forcedRoll: 70);
                Check(r1.Outcome == StrikeOutcome.Damage && r2.Outcome == StrikeOutcome.Damage, "HOOK mirror: damage rolls");
                Check(sw.FlatBonusValue == 900, "HOOK mirror: 2nd identical damage repeats apron +300, got " + sw.FlatBonusValue);
            }

            // H3 巨龙赦免状: boss defeat path
            {
                var eng = MakeEngine();
                eng.StartDragonBoss();
                eng.State.Relics.Add("dragons_pardon");
                eng.State.DragonRage = 2;
                eng.State.Boss.PlayerHp = 1;
                eng.TickDragonBoss(3.0f); // dragon hits for 85 -> player HP 0
                Check(!eng.State.GameOver && eng.State.Boss.Active && !eng.State.Boss.Defeat, "HOOK pardon: boss death absorbed, fight continues");
                Check(!eng.HasRelic("dragons_pardon") && eng.State.DragonsPardonUsed, "HOOK pardon: disappears after use");
                Check(eng.State.DragonRage == 1, "HOOK pardon: lowers rage by 1, got " + eng.State.DragonRage);
                Check(eng.State.Boss.PlayerHp == eng.State.Boss.PlayerMaxHp, "HOOK pardon: rematch with full HP");
                eng.State.Boss.PlayerHp = 1;
                eng.TickDragonBoss(3.0f);
                Check(eng.State.GameOver && eng.State.Boss.Defeat, "HOOK pardon: second boss death is game over (once only)");
            }
            {
                var eng = MakeEngine();
                eng.StartDragonBoss();
                eng.State.Relics.Add("dragons_pardon");
                eng.TickDragonBoss(121f); // timeout
                Check(!eng.State.GameOver && eng.State.Boss.Active && eng.State.Boss.TimeLeft > 100f, "HOOK pardon: boss timeout absorbed, timer restarted");
                Check(!eng.HasRelic("dragons_pardon"), "HOOK pardon: timeout use removes relic");
            }
            {
                var eng = MakeEngine();
                eng.StartDragonBoss();
                eng.TickDragonBoss(121f);
                Check(eng.State.GameOver && eng.State.Boss.Defeat, "HOOK boss timeout without pardon: game over");
            }
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("dragons_pardon");
                eng.State.DragonRage = 2;
                for (int k = 0; k < 3 && !eng.State.GameOver && eng.HasRelic("dragons_pardon"); k++)
                {
                    foreach (var s in eng.State.Swords) s.OnAltar = false;
                    eng.RingTributeBell();
                }
                Check(eng.State.DragonRage == 2 && !eng.State.GameOver && !eng.HasRelic("dragons_pardon"), "HOOK pardon: tribute 3rd warning saved, rage 2, relic gone; rage=" + eng.State.DragonRage);
            }

            // H4 重获黎明的圣剑: spawn path applies inherited -1.5%/level
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("dawn_restored_holy_sword");
                var sw = eng.GetSelectedSword();
                sw.Level = 20;
                eng.State.Swords.RemoveAll(s => s.Id != sw.Id);
                eng.StrikeSword(forcedRoll: 0, skipRescuePrompt: true);
                Check(eng.State.Swords.Count == 0 && eng.State.PendingDawnBreakLevels == 20, "HOOK dawn: pending break levels 20 after shatter");
                var n = eng.SpawnNewSword(0);
                Check(n.Level == 14 && n.Inherited && n.DawnInheritBreakLevels == 20, "HOOK dawn: spawned inheritor carries 20 levels, got " + n.DawnInheritBreakLevels);
                Check(eng.State.PendingDawnBreakLevels == 0, "HOOK dawn: pending cleared");
                var plain = MakeEngine();
                var ps = plain.GetSelectedSword(); ps.Level = 14;
                int baseBreak = plain.GetEffectiveTickets(ps).Destroy;
                int got = eng.GetEffectiveTickets(n).Destroy;
                Check(Math.Abs(got - baseBreak * 0.70) <= 1.5, "HOOK dawn: +20 break -> -30% break on inheritor, got " + got + " base " + baseBreak);
            }
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("dawn_restored_holy_sword");
                var sw = eng.GetSelectedSword();
                sw.Level = 20;
                eng.StrikeSword(forcedRoll: 0, skipRescuePrompt: true);
                bool found = false;
                foreach (var s in eng.State.Swords) if (s.Inherited) { found = true; Check(s.DawnInheritBreakLevels == 20, "HOOK dawn: existing unhammered inheritor carries 20"); }
                Check(found, "HOOK dawn: existing path inheritor found");
            }

            // H5 多巴胺注射器
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("dopamine_syringe");
                var sw = eng.GetSelectedSword();
                sw.Level = 15; sw.PreheatLeft = 50;
                for (int i = 0; i < 10; i++) eng.StrikeSword(forcedRoll: 300); // Maintain
                Check(sw.DopamineStacks == 10, "HOOK dopamine: stacks cap at 10, got " + sw.DopamineStacks);
                sw.PreheatLeft = 0;
                int br = eng.GetEffectiveTickets(sw).Destroy;
                Check(Math.Abs(br - 273) <= 3, "HOOK dopamine: +15 after 10 uninterrupted ~27.3% break, got " + br);
                Check(Math.Abs(eng.GetForgeSpeedMult(sw) - 1.5f) < 1e-4, "HOOK dopamine: +50% speed outside frenzy, got " + eng.GetForgeSpeedMult(sw));
                eng.ReleaseHammer();
                Check(sw.DopamineStacks == 0, "HOOK dopamine: letting go resets stacks");
                Check(eng.GetEffectiveTickets(sw).Destroy == 545, "HOOK dopamine: break back to 54.5% after release, got " + eng.GetEffectiveTickets(sw).Destroy);
                Check(Math.Abs(eng.GetForgeSpeedMult(sw) - 1.0f) < 1e-4, "HOOK dopamine: speed back to 1 after release");
            }
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("dopamine_syringe");
                var sw = eng.GetSelectedSword();
                sw.Level = 15; sw.PreheatLeft = 50;
                for (int i = 0; i < 4; i++) eng.StrikeSword(forcedRoll: 300);
                eng.State.Frenzy.Active = true; eng.State.Frenzy.SwordId = sw.Id; eng.State.Frenzy.TimeLeft = 4f;
                eng.StrikeSword(forcedRoll: 999);
                Check(sw.DopamineStacks == 4, "HOOK dopamine: frenzy strikes do not add stacks, got " + sw.DopamineStacks);
                Check(Math.Abs(eng.GetForgeSpeedMult(sw) - 1.0f) < 1e-4, "HOOK dopamine: no speed bonus during frenzy");
            }

            // H6 骨灰王之鞘: break on the 2nd strike records the previous result
            {
                var eng = MakeEngine();
                eng.State.Relics.Add("ossuary_kings_scabbard");
                var sw = eng.GetSelectedSword();
                sw.Level = 10; sw.PreheatLeft = 5;
                eng.StrikeSword(forcedRoll: 999);
                sw.PreheatLeft = 0;
                eng.StrikeSword(forcedRoll: 0, skipRescuePrompt: true);
                Check(eng.State.OssuaryTicketGreat == 1, "HOOK ossuary: previous Great recorded when broken on 2nd strike, got " + eng.State.OssuaryTicketGreat);
            }

            // H7 削命之刃: shop slot carries a displayed result
            {
                bool seen = false; bool varied = false; int first = 0;
                for (int seed = 1; seed < 400 && !(seen && varied); seed++)
                {
                    var eng = MakeEngine(seed);
                    eng.State.Day = 12;
                    eng.State.VendingSwordCoins = 0;
                    eng.RerollRelics(true);
                    foreach (var slot in eng.State.ShopRelics)
                    {
                        if (slot.RelicId == "fate_carving_knife")
                        {
                            Check(slot.DisplayedFateOutcome >= 1 && slot.DisplayedFateOutcome <= 5, "HOOK fate knife: displayed result 1..5");
                            if (!seen) { first = slot.DisplayedFateOutcome; seen = true; }
                            else if (slot.DisplayedFateOutcome != first) varied = true;
                        }
                    }
                }
                Check(seen, "HOOK fate knife: appeared in shop samples");
                Check(varied, "HOOK fate knife: displayed result varies");
            }

            // Save/Load persists relic hook state
            {
                var eng = MakeEngine(7);
                eng.State.Swords[0].DopamineStacks = 6;
                eng.State.Swords[0].DawnInheritBreakLevels = 3;
                eng.State.GhostMerchant.DisplaySlots = 6;
                eng.State.DragonsPardonUsed = true;
                eng.State.ShopRelics.Clear();
                eng.State.ShopRelics.Add(new ShopRelicSlot { RelicId = "fate_carving_knife", Bought = false, DisplayedFateOutcome = 4 });
                var eng2 = MakeEngine(8);
                bool ok = eng2.LoadFromJson(eng.SaveToJson());
                Check(ok && eng2.State.Swords[0].DopamineStacks == 6, "SAVE dopamine stacks persist");
                Check(ok && eng2.State.Swords[0].DawnInheritBreakLevels == 3, "SAVE dawn inherit break levels persist");
                Check(ok && eng2.GetGhostMerchantDisplaySlots() == 6, "SAVE ghost display slots persist");
                Check(ok && eng2.State.DragonsPardonUsed, "SAVE dragon pardon used persists");
                Check(ok && eng2.State.ShopRelics.Count == 1 && eng2.State.ShopRelics[0].DisplayedFateOutcome == 4, "SAVE fate knife displayed result persists");
                var eng3 = MakeEngine(9);
                Check(eng3.LoadFromJson("{\"day\":2}") && eng3.State.GhostMerchant.DisplaySlots == 4 && !eng3.State.DragonsPardonUsed, "SAVE old save without relic fields loads defaults");
            }



            // ================= ba47a12 fix round =================
            // Shop rarity-first + meta unlock gate (3000 offers per band via 1000 seeds x 3 refreshes)
            {
                int[][] bands = new int[][] {
                    new int[] { 3, 5 },
                    new int[] { 10, 12 },
                    new int[] { 18, 20 }
                };
                double[] expRare = new double[] { 25.0, 45.0, 45.0 };
                double[] expLeg = new double[] { 0.0, 15.0, 30.0 };
                string[] labels = new string[] { "days2-7", "days8-15", "days16+" };
                for (int bi = 0; bi < bands.Length; bi++)
                {
                    int d0 = bands[bi][0], d1 = bands[bi][1];
                    int n = 0, c = 0, r = 0, l = 0;
                    for (int seed = 1; seed <= 1000; seed++)
                    {
                        var eng = MakeEngine(seed);
                        for (int refresh = 0; refresh < 3; refresh++)
                        {
                            eng.State.Day = (refresh % 2 == 0) ? d0 : d1;
                            eng.State.AdRerollUsedToday = false;
                            eng.RerollRelics(true);
                            foreach (var slot in eng.State.ShopRelics)
                            {
                                var def = ForgeData.GetRelic(slot.RelicId);
                                Check(def != null, "SHOP slot relic exists");
                                Check(!def.RequiresMetaUnlock, "SHOP locked meta relic must not appear: " + slot.RelicId);
                                n++;
                                if (def.Rarity == RelicRarity.Common) c++;
                                else if (def.Rarity == RelicRarity.Rare) r++;
                                else l++;
                            }
                        }
                    }
                    double pr = 100.0 * r / n, pl = 100.0 * l / n, pc = 100.0 * c / n;
                    Console.WriteLine("SHOP " + labels[bi] + " n=" + n + " common=" + pc.ToString("0.0") + "% rare=" + pr.ToString("0.0") + "% legendary=" + pl.ToString("0.0") + "%");
                    Check(Math.Abs(pr - expRare[bi]) < 5.0, "SHOP " + labels[bi] + " rare%~" + expRare[bi] + " got " + pr.ToString("0.0"));
                    Check(Math.Abs(pl - expLeg[bi]) < 5.0, "SHOP " + labels[bi] + " legendary%~" + expLeg[bi] + " got " + pl.ToString("0.0"));
                }

                bool saw = false;
                for (int seed = 1; seed <= 800 && !saw; seed++)
                {
                    var eng = MakeEngine(seed);
                    eng.State.Day = 16;
                    eng.UnlockMetaRelic("undying_wick");
                    eng.RerollRelics(true);
                    foreach (var slot in eng.State.ShopRelics)
                        if (slot.RelicId == "undying_wick") saw = true;
                }
                Check(saw, "SHOP unlocked achievement relic can appear");
            }

            // Crystal ball: reveal == next strike; invalidated when tickets change
            {
                var eng = MakeEngine(11);
                eng.State.Relics.Add("ownerless_crystal_ball");
                eng.State.CrystalBallCharges = 7;
                var sw = eng.GetSelectedSword();
                sw.PreheatLeft = 50;
                var use = eng.UseCrystalBall();
                Check(use.Ok, "CRYSTAL use ok");
                int revealed = eng.State.CrystalBallReveal;
                Check(revealed >= 0 && revealed <= 4, "CRYSTAL reveal set");
                var strike = eng.StrikeSword();
                Check(strike.Ok && (int)strike.Outcome == revealed, "CRYSTAL next strike equals reveal, got " + strike.Outcome + " vs " + (StrikeOutcome)revealed);
                Check(eng.State.CrystalBallReveal < 0, "CRYSTAL reveal consumed");
            }
            {
                var eng = MakeEngine(12);
                eng.State.Relics.Add("ownerless_crystal_ball");
                eng.State.CrystalBallCharges = 7;
                eng.GetSelectedSword().PreheatLeft = 0;
                eng.UseCrystalBall();
                eng.State.FateKnifeRemoved = 4;
                var strike = eng.StrikeSword();
                Check(strike.Ok, "CRYSTAL invalidate strike ok");
                Check(eng.State.CrystalBallReveal < 0, "CRYSTAL faded after ticket change");
            }

            // Fate knife purchase removes exactly displayed outcome ticket
            {
                bool okBuy = false;
                for (int seed = 1; seed <= 500 && !okBuy; seed++)
                {
                    var eng = MakeEngine(seed);
                    eng.State.Day = 12;
                    eng.State.VendingSwordCoins = 10;
                    eng.RerollRelics(true);
                    for (int i = 0; i < eng.State.ShopRelics.Count; i++)
                    {
                        var slot = eng.State.ShopRelics[i];
                        if (slot.RelicId != "fate_carving_knife") continue;
                        int shown = slot.DisplayedFateOutcome;
                        var buy = eng.BuyRelic(i);
                        Check(buy.Ok, "FATE buy ok: " + buy.Reason);
                        Check(eng.State.FateKnifeRemoved == shown, "FATE removed == displayed " + shown + " got " + eng.State.FateKnifeRemoved);
                        okBuy = true;
                        break;
                    }
                }
                Check(okBuy, "FATE knife appeared and purchased in samples");
            }

            // Boss save round-trip
            {
                var eng = MakeEngine(21);
                eng.State.Day = 24;
                foreach (var s in eng.State.Swords) { s.Level = 20; s.OnAltar = false; }
                eng.StartDragonBoss();
                Check(eng.State.Boss.Active, "BOSS started");
                eng.TickDragonBoss(10f);
                Check(eng.State.Boss.Active && eng.State.Boss.TimeLeft > 0, "BOSS ticking");
                float left = eng.State.Boss.TimeLeft;
                int hp = eng.State.Boss.Hp;
                int php = eng.State.Boss.PlayerHp;
                bool active = eng.State.Boss.Active;
                string json = eng.SaveToJson();
                var eng2 = MakeEngine(22);
                Check(eng2.LoadFromJson(json), "BOSS load ok");
                Check(eng2.State.Boss.Active == active, "BOSS active persists got " + eng2.State.Boss.Active);
                Check(Math.Abs(eng2.State.Boss.TimeLeft - left) < 0.01f, "BOSS timeLeft persists got " + eng2.State.Boss.TimeLeft + " vs " + left);
                Check(eng2.State.Boss.Hp == hp, "BOSS hp persists");
                Check(eng2.State.Boss.PlayerHp == php, "BOSS playerHp persists");
                Check(eng2.State.Phase == GamePhase.DragonBoss, "BOSS phase persists");
            }

            // Ghost merchant: no duplicate offers, basic_iron_sword present, 6 unique slots on day 6+ with ledger
            {
                // Day 3 with 6 display slots (ledger) caps at 4 unique eligible items, zero duplicates, guarantees scale+clock+basic_iron_sword
                for (int seed = 1; seed <= 100; seed++)
                {
                    var eng = MakeEngine(seed);
                    eng.State.Day = 2;
                    eng.State.Relics.Add("wandering_ghosts_ledger");
                    foreach (var s in eng.State.Swords) { s.Level = 12; s.OnAltar = true; }
                    eng.RingTributeBell();
                    Check(eng.State.GhostMerchant.Active, "GHOST day3 active");
                    Check(eng.GetGhostMerchantDisplaySlots() == 6, "GHOST 6 slots with ledger");
                    var set = new HashSet<string>(eng.State.GhostMerchant.Offers);
                    Check(set.Count == eng.State.GhostMerchant.Offers.Count, "GHOST day3 no duplicate offers");
                    Check(eng.State.GhostMerchant.Offers.Count == 4, "GHOST day3 capped at 4 unique eligible items, got " + eng.State.GhostMerchant.Offers.Count);
                    Check(set.Contains("dragon_scale") && set.Contains("regret_clock") && set.Contains("basic_iron_sword") && set.Contains("merchant_sword"),
                        "GHOST day3 contains scale+clock+basic_iron_sword+merchant_sword");
                    foreach (var id in eng.State.GhostMerchant.Offers)
                    {
                        Check(id != "iron_blank" && id != "refined_blank", "GHOST no sword blanks: " + id);
                        Check(ForgeData.GetGhostItem(id) != null, "GHOST offer known: " + id);
                    }
                }

                // Day 6 and Day 9 with 6 display slots: 6 unique offers, zero duplicates
                foreach (int targetDay in new[] { 6, 9, 18 })
                {
                    for (int seed = 1; seed <= 50; seed++)
                    {
                        var eng = MakeEngine(seed + targetDay * 100);
                        eng.State.Day = targetDay - 1;
                        eng.State.Relics.Add("wandering_ghosts_ledger");
                        foreach (var s in eng.State.Swords) { s.Level = 25; s.OnAltar = true; }
                        eng.RingTributeBell();
                        Check(eng.State.GhostMerchant.Active, "GHOST day" + targetDay + " active");
                        var set = new HashSet<string>(eng.State.GhostMerchant.Offers);
                        Check(set.Count == eng.State.GhostMerchant.Offers.Count, "GHOST day" + targetDay + " no duplicates");
                        int expectOffers = targetDay >= 18 ? 7 : 6;
                        Check(eng.State.GhostMerchant.Offers.Count == expectOffers, "GHOST day" + targetDay + " " + expectOffers + " unique offers, got " + eng.State.GhostMerchant.Offers.Count);
                    }
                }

                // Buying basic_iron_sword gives +0 basic sword (ValueMult 1.0) and underworld_regular_pass gives 3rd free
                {
                    var eng = MakeEngine(33);
                    eng.State.Day = 2;
                    eng.State.Gold = 50000;
                    eng.State.Relics.Add("underworld_regular_pass");
                    foreach (var s in eng.State.Swords) { s.Level = 12; s.OnAltar = true; }
                    eng.RingTributeBell();
                    int before = eng.State.Swords.Count;
                    var b1 = eng.BuyGhostItemById("basic_iron_sword");
                    var b2 = eng.BuyGhostItemById("basic_iron_sword");
                    Check(b1.Ok && b2.Ok, "GHOST buy 2 basic_iron_sword ok");
                    Check(eng.State.Swords.Count == before + 3, "GHOST regular pass buy 2 iron swords -> +3 swords, got +" + (eng.State.Swords.Count - before));
                    var lastSw = eng.State.Swords[eng.State.Swords.Count - 1];
                    Check(lastSw.Level == 0 && Math.Abs(lastSw.ValueMult - 1.0) < 1e-6 && lastSw.Source == SwordSource.Delivered, "GHOST basic_iron_sword is +0 delivered basic");
                }
            }

            // HIGH 1: Meta unlocks (dopamine_syringe achievement, in-game triggers, persistence across StartNewRun & meta JSON)
            {
                var dopDef = ForgeData.GetRelic("dopamine_syringe");
                Check(dopDef != null && dopDef.UnlockKind == RelicUnlockKind.Achievement && dopDef.RequiresMetaUnlock,
                    "META dopamine_syringe marked as Achievement requiring meta unlock");

                // Locked by default: never appears in shop even at Day 20
                bool sawLocked = false;
                for (int seed = 1; seed <= 300; seed++)
                {
                    var e = MakeEngine(seed);
                    e.State.Day = 20;
                    e.RerollRelics(true);
                    foreach (var slot in e.State.ShopRelics)
                        if (slot.RelicId == "dopamine_syringe") sawLocked = true;
                }
                Check(!sawLocked, "META dopamine_syringe locked by default in shop");

                // Break 10 swords in one run -> unlocks dopamine_syringe in-game
                {
                    var e = MakeEngine(41);
                    Check(!e.IsMetaRelicUnlocked("dopamine_syringe"), "META dopamine initially locked");
                    for (int k = 0; k < 10; k++)
                    {
                        var sw = e.SpawnNewSword(10);
                        e.SelectSword(sw.Id);
                        sw.PreheatLeft = 0;
                        e.StrikeSword(forcedRoll: 0); // Destroy -> FinalizeShatter
                    }
                    Check(e.State.Stats.TotalShatters >= 10, "META 10 shatters recorded");
                    Check(e.IsMetaRelicUnlocked("dopamine_syringe"), "META dopamine_syringe unlocked after 10 shatters");

                    // Persists across StartNewRun()
                    e.StartNewRun();
                    Check(e.IsMetaRelicUnlocked("dopamine_syringe"), "META dopamine_syringe persists across StartNewRun");
                    Check(e.State.UnlockedRelics.Contains("dopamine_syringe"), "META UnlockedRelics populated after StartNewRun");

                    // Persists across separate engine via meta JSON
                    string metaJson = e.SaveMetaUnlocksToJson();
                    var e2 = MakeEngine(42);
                    Check(!e2.IsMetaRelicUnlocked("dopamine_syringe"), "META fresh engine starts locked");
                    Check(e2.LoadMetaUnlocksFromJson(metaJson), "META load json ok");
                    Check(e2.IsMetaRelicUnlocked("dopamine_syringe"), "META loaded into fresh engine");
                }

                // Masterwork +30 unlock (Citadel +30 -> unyielding_cornerstone, WorldTree +30 -> eternal_seed, Funerary +30 -> undertakers_ledger)
                {
                    var e = MakeEngine(43);
                    e.SpawnNewSword(30, null, SwordSource.Delivered, DeliveryLane.CitadelHoly, 0, SwordFamily.Citadel);
                    Check(e.IsMetaRelicUnlocked("unyielding_cornerstone"), "META Citadel +30 unlocks unyielding_cornerstone");
                    e.SpawnNewSword(30, null, SwordSource.Merchant, null, null, SwordFamily.WorldTree);
                    Check(e.IsMetaRelicUnlocked("eternal_seed"), "META WorldTree +30 unlocks eternal_seed");
                    e.SpawnNewSword(30, null, SwordSource.Merchant, null, null, SwordFamily.Funerary);
                    Check(e.IsMetaRelicUnlocked("undertakers_ledger"), "META Funerary +30 unlocks undertakers_ledger");
                }

                // Achievement unlocks: undying_wick (5 frenzies), royal_change (5x tribute), dragons_pardon (full tribute at 1 warning left),
                // wandering_ghosts_ledger (buy all stock), sickle_and_hammer (defeat dragon), lifetime_contract (3 endless tributes)
                {
                    var e = MakeEngine(44);
                    var sw = e.GetSelectedSword();
                    sw.PreheatLeft = 50;
                    for (int f = 0; f < 5; f++)
                    {
                        e.State.Frenzy.Active = false;
                        sw.FrenzyPips = e.GetFrenzyRequiredPips();
                        e.StrikeSword(forcedRoll: 600);
                    }
                    Check(e.IsMetaRelicUnlocked("undying_wick"), "META 5 frenzies unlocks undying_wick");

                    // 5x tribute + 1 warning remaining
                    e.State.Day = 1;
                    e.State.DragonRage = ForgeData.MaxDragonRage - 1;
                    var bigSw = e.SpawnNewSword(12);
                    bigSw.OnAltar = true;
                    e.RingTributeBell();
                    Check(e.IsMetaRelicUnlocked("royal_change"), "META >=5x tribute unlocks royal_change");
                    Check(e.IsMetaRelicUnlocked("dragons_pardon"), "META full tribute at 1 warning left unlocks dragons_pardon");

                    // Buy all ghost merchant stock -> wandering_ghosts_ledger
                    e.State.Day = 2;
                    e.State.Gold = 5000000;
                    foreach (var s in e.State.Swords) { s.Level = 12; s.OnAltar = true; }
                    e.RingTributeBell();
                    var offerCopy = new List<string>(e.State.GhostMerchant.Offers);
                    foreach (var oid in offerCopy)
                    {
                        while (e.State.GhostMerchant.Stock.TryGetValue(oid, out int rem) && rem > 0)
                        {
                            var res = e.BuyGhostItemById(oid);
                            if (!res.Ok) break;
                        }
                    }
                    Check(e.IsMetaRelicUnlocked("wandering_ghosts_ledger"), "META buying all merchant stock unlocks wandering_ghosts_ledger");

                    // Defeat dragon -> sickle_and_hammer
                    e.State.Day = 24;
                    var bossSw = e.SpawnNewSword(35);
                    bossSw.OnAltar = false;
                    e.StartDragonBoss();
                    e.State.Boss.Hp = 1;
                    var atk = e.AttackDragonBoss(false);
                    Check(atk.Victory && e.IsMetaRelicUnlocked("sickle_and_hammer"), "META dragon victory unlocks sickle_and_hammer");

                    // Endless mode 3 full tributes -> lifetime_contract
                    e.StartEndlessMode();
                    for (int t = 0; t < 3; t++)
                    {
                        var esw = e.SpawnNewSword(35);
                        esw.OnAltar = true;
                        e.RingTributeBell();
                    }
                    Check(e.IsMetaRelicUnlocked("lifetime_contract"), "META 3 endless tributes unlocks lifetime_contract");
                }
            }

            // HIGH 2: Crystal ball requires sword on anvil, bound to specific sword id, switching swords does NOT consume reveal
            {
                var eng = MakeEngine(51);
                eng.State.Relics.Add("ownerless_crystal_ball");
                eng.State.CrystalBallCharges = 7;

                // Fails when selected sword is on altar
                var swA = eng.State.Swords[0];
                var swB = eng.State.Swords[1];
                swA.PreheatLeft = 20;
                swB.PreheatLeft = 20;
                swA.OnAltar = true;
                eng.SelectSword(swA.Id);
                var failAltar = eng.UseCrystalBall();
                Check(!failAltar.Ok, "CRYSTAL fails when sword is on altar");

                // Put swA back on anvil -> reveal succeeds and binds to swA
                swA.OnAltar = false;
                var okUse = eng.UseCrystalBall();
                Check(okUse.Ok, "CRYSTAL succeeds on anvil");
                int rev = eng.State.CrystalBallReveal;
                Check(eng.State.CrystalBallSwordId == swA.Id, "CRYSTAL bound to swA id");
                Check(eng.HasValidCrystalBallRevealFor(swA), "CRYSTAL valid for swA");
                Check(!eng.HasValidCrystalBallRevealFor(swB), "CRYSTAL NOT valid for swB (even with identical probs)");
                Check(okUse.Message.Contains(ForgeEngine.FormatOutcomeName((StrikeOutcome)rev)), "CRYSTAL message shows Chinese outcome name");

                // Switch to swB (identical probs) and strike -> must NOT consume swA's reveal
                eng.SelectSword(swB.Id);
                var strikeB = eng.StrikeSword();
                Check(strikeB.Ok, "CRYSTAL strike on swB ok");
                Check(eng.State.CrystalBallReveal == rev && eng.State.CrystalBallSwordId == swA.Id,
                    "CRYSTAL reveal preserved when striking another sword");

                // Save/Load preserves CrystalBallSwordId
                string json = eng.SaveToJson();
                var engLoaded = MakeEngine(52);
                Check(engLoaded.LoadFromJson(json), "CRYSTAL load ok");
                Check(engLoaded.State.CrystalBallSwordId == swA.Id && engLoaded.State.CrystalBallReveal == rev,
                    "CRYSTAL sword id & reveal survive save/load");

                // Switch back to swA -> consumes exact revealed outcome
                engLoaded.SelectSword(swA.Id);
                var strikeA = engLoaded.StrikeSword();
                Check(strikeA.Ok && (int)strikeA.Outcome == rev, "CRYSTAL striking bound swA consumes exact reveal");
                Check(engLoaded.State.CrystalBallReveal < 0 && engLoaded.State.CrystalBallSwordId == 0, "CRYSTAL cleared after consuming");
            }

            // MEDIUM 6: Cool Stardust adds exactly +3 Frenzy pips (matching description +3)
            {
                var eng = MakeEngine(61);
                eng.State.Items["cool_stardust"] = 2;
                var sw = eng.GetSelectedSword();
                sw.FrenzyPips = 1;
                var r = eng.UseCoolStardust();
                Check(r.Ok && sw.FrenzyPips == 4, "STARDUST adds +3 pips (1 -> 4), got " + sw.FrenzyPips);
                Check(r.Message.Contains("+3"), "STARDUST message says +3, got " + r.Message);
            }


            // ======================= v8 logic round =======================
            // V8-5 商人信用架: independent extra slot from day 18 until bought (merchant.md)
            {
                Action<ForgeEngine, int> gotoDay = (e, target) =>
                {
                    while (e.State.Day < target)
                    {
                        foreach (var s in e.State.Swords) { s.Level = 30; s.OnAltar = true; }
                        e.RingTributeBell();
                        if (e.State.GameOver) break;
                    }
                };
                foreach (bool ledger in new[] { false, true })
                {
                    int normal = ledger ? 6 : 4;
                    for (int seed = 1; seed <= 60; seed++)
                    {
                        var eng = MakeEngine(seed * 7 + (ledger ? 1 : 0));
                        if (ledger) eng.State.Relics.Add("wandering_ghosts_ledger");
                        eng.State.Day = 17;
                        gotoDay(eng, 18);
                        Check(eng.State.Day == 18 && eng.State.GhostMerchant.Active, "V8 credit: day 18 merchant arrived");
                        var offers = eng.State.GhostMerchant.Offers;
                        Check(offers.Contains("credit_stand"), "V8 credit: credit stand offered on day 18");
                        Check(offers.Count == normal + 1, "V8 credit: " + (normal + 1) + " offers (ledger=" + ledger + "), got " + offers.Count);
                        int nonCredit = 0; foreach (var o in offers) if (o != "credit_stand") nonCredit++;
                        Check(nonCredit == normal, "V8 credit: normal offers not displaced, got " + nonCredit);
                        Check(new HashSet<string>(offers).Count == offers.Count, "V8 credit: no duplicates");
                        Check(eng.GetGhostMerchantDisplaySlots() == normal + 1, "V8 credit: display slots " + (normal + 1) + ", got " + eng.GetGhostMerchantDisplaySlots());

                        // Buy the credit stand -> its own slot disappears, back to normal count on next visit
                        eng.State.Gold = 100000000L;
                        var buy = eng.BuyGhostItemById("credit_stand");
                        Check(buy.Ok && eng.State.ExtraRelicSlots == 1, "V8 credit: purchase ok");
                        Check(!eng.State.GhostMerchant.Offers.Contains("credit_stand"), "V8 credit: removed after purchase");
                        Check(eng.GetGhostMerchantDisplaySlots() == normal, "V8 credit: display slots back to " + normal);
                        eng.State.Day = 20;
                        gotoDay(eng, 21);
                        Check(eng.State.Day == 21 && eng.State.GhostMerchant.Active, "V8 credit: day 21 merchant");
                        Check(!eng.State.GhostMerchant.Offers.Contains("credit_stand"), "V8 credit: not offered after purchase");
                        Check(eng.State.GhostMerchant.Offers.Count == normal, "V8 credit: " + normal + " offers after purchase, got " + eng.State.GhostMerchant.Offers.Count);
                    }
                }
                // Day 15 visit: no credit stand
                {
                    var eng = MakeEngine(5);
                    eng.State.Day = 14;
                    gotoDay(eng, 15);
                    Check(eng.State.GhostMerchant.Active && !eng.State.GhostMerchant.Offers.Contains("credit_stand")
                        && eng.State.GhostMerchant.Offers.Count == 4 && eng.GetGhostMerchantDisplaySlots() == 4, "V8 credit: day 15 has 4 offers, no credit stand");
                }
                // Buying by index of the 7th offer works
                {
                    var eng = MakeEngine(9);
                    eng.State.Relics.Add("wandering_ghosts_ledger");
                    eng.State.Day = 17;
                    gotoDay(eng, 18);
                    int idx = eng.State.GhostMerchant.Offers.IndexOf("credit_stand");
                    eng.State.Gold = 100000000L;
                    Check(idx >= 0 && eng.BuyGhostItem(idx).Ok, "V8 credit: buy credit stand by offer index " + idx);
                }
            }

            // V8-6 same-day shop repeat weight decay (shopodds.md), resets next day
            {
                Func<int, int, double> repeatRate = (rerolls, seedBase) =>
                {
                    int repeats = 0, total = 0;
                    for (int seed = 1; seed <= 400; seed++)
                    {
                        var eng = MakeEngine(seed * 31 + seedBase);
                        eng.State.Day = 5;
                        eng.State.ShopSeenToday.Clear();
                        eng.State.Gold = 1000000000L;
                        eng.State.WornVoucherRerollsLeft = 0;
                        // fresh roll for the day
                        eng.RerollRelics(false);
                        var seen = new HashSet<string>();
                        foreach (var s in eng.State.ShopRelics) seen.Add(s.RelicId);
                        for (int k = 0; k < rerolls; k++)
                        {
                            eng.State.WornVoucherRerollsLeft = 0;
                            eng.RerollRelics(false);
                            foreach (var s in eng.State.ShopRelics)
                            {
                                total++;
                                if (seen.Contains(s.RelicId)) repeats++;
                                seen.Add(s.RelicId);
                            }
                        }
                    }
                    return total == 0 ? 0 : (double)repeats / total;
                };
                double decayed = repeatRate(6, 1);
                Console.WriteLine("V8 shop decay: repeat-of-already-seen rate over 6 rerolls = " + decayed.ToString("0.000"));
                Check(decayed < 0.60, "V8 decay: repeats limited, rate " + decayed.ToString("0.000"));

                // Compare against a no-decay baseline: clear seen counts before every reroll.
                {
                    int repeats = 0, total = 0;
                    for (int seed = 1; seed <= 400; seed++)
                    {
                        var eng = MakeEngine(seed * 31 + 1);
                        eng.State.Day = 5;
                        eng.State.ShopSeenToday.Clear();
                        eng.State.Gold = 1000000000L;
                        eng.State.WornVoucherRerollsLeft = 0;
                        eng.RerollRelics(false);
                        var seen = new HashSet<string>();
                        foreach (var s in eng.State.ShopRelics) seen.Add(s.RelicId);
                        for (int k = 0; k < 6; k++)
                        {
                            eng.State.ShopSeenToday.Clear();
                            eng.State.WornVoucherRerollsLeft = 0;
                            eng.RerollRelics(false);
                            foreach (var s in eng.State.ShopRelics)
                            {
                                total++;
                                if (seen.Contains(s.RelicId)) repeats++;
                                seen.Add(s.RelicId);
                            }
                        }
                    }
                    double baseline = (double)repeats / total;
                    Console.WriteLine("V8 shop no-decay baseline repeat rate = " + baseline.ToString("0.000"));
                    Check(decayed < baseline * 0.85, "V8 decay: repeat rate drops vs no-decay baseline " + decayed.ToString("0.000") + " < " + baseline.ToString("0.000"));
                }

                // Seen counts recorded and persisted
                {
                    var eng = MakeEngine(77);
                    eng.State.Day = 5;
                    eng.State.ShopSeenToday.Clear();
                    eng.State.Gold = 1000000000L;
                    eng.RerollRelics(false);
                    eng.RerollRelics(false);
                    int sum = 0; foreach (var kv in eng.State.ShopSeenToday) sum += kv.Value;
                    Check(sum == 6, "V8 decay: 2 rolls x 3 cases recorded, got " + sum);
                    var eng2 = MakeEngine(78);
                    Check(eng2.LoadFromJson(eng.SaveToJson()), "V8 decay: load");
                    bool same = eng2.State.ShopSeenToday.Count == eng.State.ShopSeenToday.Count;
                    foreach (var kv in eng.State.ShopSeenToday)
                        if (!eng2.State.ShopSeenToday.TryGetValue(kv.Key, out int c) || c != kv.Value) same = false;
                    Check(same, "V8 decay: seen counts survive save/load");

                    // next day resets
                    eng.State.Day = 5;
                    foreach (var s in eng.State.Swords) { s.Level = 30; s.OnAltar = true; }
                    eng.RingTributeBell();
                    Check(eng.State.Day == 6, "V8 decay: advanced to day 6");
                    int sum2 = 0; foreach (var kv in eng.State.ShopSeenToday) sum2 += kv.Value;
                    Check(sum2 == eng.State.ShopRelics.Count, "V8 decay: next day resets seen counts (only morning roll), got " + sum2);
                    eng.StartNewRun();
                    int sum3 = 0; foreach (var kv in eng.State.ShopSeenToday) sum3 += kv.Value;
                    Check(sum3 <= eng.State.ShopRelics.Count, "V8 decay: StartNewRun resets seen counts, got " + sum3);
                }
            }

            // V8-7 edge cases
            {
                // 不屈誓言: 70% on Damage -> level kept (net 0)
                var eng = MakeEngine();
                eng.State.Relics.Add("unbroken_oath");
                var sw = eng.GetSelectedSword();
                sw.Level = 4; sw.PreheatLeft = 50;
                var r = eng.StrikeSword(forcedRoll: 70, forcedOathRoll: 0.20);
                Check(r.Outcome == StrikeOutcome.Damage && sw.Level == 4, "V8 oath: triggered -> level unchanged (net 0), got " + sw.Level);
                sw.Level = 4;
                eng.StrikeSword(forcedRoll: 70, forcedOathRoll: 0.95);
                Check(sw.Level == 3, "V8 oath: not triggered -> -1 level, got " + sw.Level);

                // 裂开的双镜 repeats multiplier bonuses too (cold teacup x1.08 on Hold)
                var e2 = MakeEngine();
                e2.State.Relics.Add("split_twin_mirror");
                e2.State.Relics.Add("cold_teacup");
                var s2 = e2.GetSelectedSword();
                s2.PreheatLeft = 50;
                long v0 = e2.GetSwordValue(s2);
                e2.StrikeSword(forcedRoll: 300);
                long v1 = e2.GetSwordValue(s2);
                e2.StrikeSword(forcedRoll: 300);
                long v2 = e2.GetSwordValue(s2);
                double cupGain = v0 * 0.08;
                Check(Math.Abs((v2 - v1) - (cupGain + v1 * 0.08)) <= 2.0 || (v2 - v1) > (v1 - v0) * 1.5,
                    "V8 mirror: 2nd identical Hold repeats teacup multiplier gain; deltas " + (v1 - v0) + ", " + (v2 - v1));
                Check(Math.Abs(s2.ValueMult - 1.08 * 1.08) < 1e-9, "V8 mirror: teacup multiplier itself not re-applied");

                // 骨灰王之鞘: previous result is never Break (a Break ends the sword), grants ticket for prior non-break outcome
                var e3 = MakeEngine();
                e3.State.Relics.Add("ossuary_kings_scabbard");
                var s3 = e3.GetSelectedSword();
                s3.Level = 8;
                e3.StrikeSword(forcedRoll: 500);
                e3.StrikeSword(forcedRoll: 0, skipRescuePrompt: true);
                Check(e3.State.OssuaryTicketSuccess + e3.State.OssuaryTicketGreat + e3.State.OssuaryTicketMaintain + e3.State.OssuaryTicketDamage >= 1,
                    "V8 ossuary: previous result ticket gained");

                // 多巴胺: stacks persist across uninterrupted strikes, reset on release
                var e4 = MakeEngine();
                e4.State.Relics.Add("dopamine_syringe");
                var s4 = e4.GetSelectedSword();
                s4.PreheatLeft = 50;
                for (int i = 0; i < 3; i++) e4.StrikeSword(forcedRoll: 500);
                Check(s4.DopamineStacks == 3, "V8 dopamine: 3 uninterrupted strikes -> 3 stacks, got " + s4.DopamineStacks);
                e4.ReleaseHammer();
                Check(s4.DopamineStacks == 0, "V8 dopamine: release resets");
            }

            // ==================== V11 mobile: starter 3-pick dedup + Chinese relic text ====================
            {
                int dupSeeds = 0, wrongCount = 0;
                var v11PoolDistinct = new HashSet<string>(ForgeData.StarterPoolIds);
                for (int seed = 1; seed <= 500; seed++)
                {
                    var e = new ForgeEngine(new SystemRng(seed));
                    e.StartNewRun();
                    var ch = e.State.StarterRelicChoices;
                    if (ch.Count != 3) wrongCount++;
                    var seen = new HashSet<string>();
                    bool dup = false;
                    for (int i = 0; i < ch.Count; i++)
                    {
                        if (!seen.Add(ch[i]) || !v11PoolDistinct.Contains(ch[i])) dup = true;
                    }
                    if (dup) dupSeeds++;
                }
                Check(dupSeeds == 0, "V11 starter: 500 seeds Day 1 3-pick has 0 duplicate relic IDs, dup seeds = " + dupSeeds);
                Check(wrongCount == 0, "V11 starter: 500 seeds Day 1 3-pick always offers 3 relics, wrong = " + wrongCount);
                Check(v11PoolDistinct.Count == ForgeData.StarterPoolIds.Length, "V11 starter: starter pool itself has distinct IDs");

                // relic shop 3-slot offers also never repeat an ID
                int shopDup = 0;
                for (int seed = 1; seed <= 200; seed++)
                {
                    var e = MakeEngine(seed);
                    var seen = new HashSet<string>();
                    for (int i = 0; i < e.State.ShopRelics.Count; i++)
                        if (!seen.Add(e.State.ShopRelics[i].RelicId)) shopDup++;
                }
                Check(shopDup == 0, "V11 shop: 200 seeds relic shop offers have 0 duplicate IDs, dups = " + shopDup);

                // loaded save with duplicated starter choices is sanitized
                var es = new ForgeEngine(new SystemRng(7));
                es.StartNewRun();
                string sj = es.SaveToJson();
                var el = new ForgeEngine(new SystemRng(8));
                bool loaded = el.LoadFromJson(sj);
                bool clean = loaded;
                var seenL = new HashSet<string>();
                for (int i = 0; i < el.State.StarterRelicChoices.Count; i++)
                    if (!seenL.Add(el.State.StarterRelicChoices[i])) clean = false;
                Check(clean && el.State.StarterRelicChoices.Count == 3, "V11 starter: save/load keeps 3 distinct starter choices");

                string[] englishMarkers = { "When a sword", "Convert ", "Every ", "Each ", "ticket", "sword", "Break", "Hold", "Success", "Frenzy", "Damage" };
                int badRelics = 0;
                for (int i = 0; i < ForgeData.Relics.Length; i++)
                {
                    var r = ForgeData.Relics[i];
                    bool ok = !string.IsNullOrWhiteSpace(r.Name) && HasCjk(r.Name)
                              && !string.IsNullOrWhiteSpace(r.ShortDesc) && HasCjk(r.ShortDesc)
                              && !string.IsNullOrWhiteSpace(r.Description) && HasCjk(r.Description);
                    for (int m = 0; m < englishMarkers.Length && ok; m++)
                    {
                        if (r.ShortDesc.Contains(englishMarkers[m]) || r.Description.Contains(englishMarkers[m])) ok = false;
                    }
                    if (!ok) { badRelics++; Console.Error.WriteLine("[V11] non-Chinese relic text: " + r.Id + " | " + r.ShortDesc + " | " + r.Description); }
                }
                Check(ForgeData.Relics.Length >= 81, "V11 relics: table has all relics, count = " + ForgeData.Relics.Length);
                Check(badRelics == 0, "V11 relics: every relic Name/ShortDesc/Description is non-empty Chinese, bad = " + badRelics);

                int badGhost = 0;
                for (int i = 0; i < ForgeData.GhostItems.Length; i++)
                {
                    var g = ForgeData.GhostItems[i];
                    if (string.IsNullOrWhiteSpace(g.Name) || !HasCjk(g.Name) || string.IsNullOrWhiteSpace(g.Description) || !HasCjk(g.Description)) badGhost++;
                }
                Check(badGhost == 0, "V11 ghost items: every ghost item Name/Description is Chinese, bad = " + badGhost);

                // ShortDesc must be distinguishable: no two starter relics share the same card text (the phone
                // screenshot showed two "Convert 2 Hold tickets i…" cards = worn_whetstone + thorn_weight).
                var whet = ForgeData.GetRelic("worn_whetstone");
                var thorn = ForgeData.GetRelic("thorn_weight");
                Check(whet != null && thorn != null && whet.ShortDesc != thorn.ShortDesc,
                    "V11 starter: worn_whetstone and thorn_weight card texts differ");
            }

            // ---- P0-1: Lossless Save/Load Reflection Round-Trip & Old-Save Compatibility ----
            {
                // 1. Reflection round-trip with EVERY public/serialized field set to a non-default value
                var engFull = new ForgeEngine(new SystemRng(101));
                engFull.StartNewRun();
                int seed = 1;
                PopulateNonDefaultRecursive(engFull.State, ref seed, "RunState");
                string fullJson = engFull.SaveToJson();
                var engLoaded = new ForgeEngine(new SystemRng(202));
                bool loadOk = engLoaded.LoadFromJson(fullJson);
                Check(loadOk, "P0-1 reflection round-trip: LoadFromJson returned true");

                var mismatches = new List<string>();
                int fieldsChecked = 0;
                CompareFieldsRecursive(engFull.State, engLoaded.State, "RunState", mismatches, ref fieldsChecked);
                if (mismatches.Count > 0)
                {
                    foreach (var mm in mismatches) Console.Error.WriteLine("[P0-1 MISMATCH] " + mm);
                }
                Check(fieldsChecked >= 140, "P0-1 reflection round-trip: checked all fields (count=" + fieldsChecked + ")");
                Check(mismatches.Count == 0, "P0-1 reflection round-trip: 0 field mismatches (actual=" + mismatches.Count + ")");

                // 2. Nullable nested snapshots (PendingShatter / PrevStrikeSnapshot) round-trip as null
                engFull.State.PendingShatter = null;
                engFull.State.PrevStrikeSnapshot = null;
                string nullSnapJson = engFull.SaveToJson();
                var engNullLoaded = new ForgeEngine(new SystemRng(303));
                Check(engNullLoaded.LoadFromJson(nullSnapJson), "P0-1 null snapshots: LoadFromJson returned true");
                Check(engNullLoaded.State.PendingShatter == null && engNullLoaded.State.PrevStrikeSnapshot == null,
                    "P0-1 null snapshots: PendingShatter and PrevStrikeSnapshot stay null");

                // 3. Backward compatibility with an authentic old-format save JSON produced by baseline main (a88a76b)
                const string oldMainSaveJson = "{\"day\":3,\"phase\":0,\"gold\":2500,\"dragonRage\":0,\"nextSwordId\":4,\"selectedSwordId\":1,\"vendingSwordCoins\":0,\"rerollsToday\":0,\"chaliceTributeToday\":0,\"giantSpineCharge\":0,\"giantSpineShields\":0,\"wireSheathUsedToday\":false,\"twinCountToday\":0,\"smithWillLeft\":2,\"pendingInheritLevel\":0,\"dragonDefeated\":false,\"endlessMode\":false,\"gameOver\":false,\"adRageForgiveUsedInRun\":false,\"relics\":[\"iron_comb\"],\"starterRelics\":[],\"shopRelics\":[],\"swords\":[{\"id\":1,\"level\":2,\"baseValue\":320,\"greatMult\":1,\"strikes\":2,\"preheated\":true,\"preheatLeft\":1,\"frenzyPips\":2,\"damageStacks\":0,\"painBuff\":true,\"unyieldingUsed\":false,\"peakValue\":720,\"peakLevel\":2,\"source\":0,\"lane\":2,\"familyBranch\":0,\"family\":0,\"onAltar\":false,\"inherited\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0},{\"id\":2,\"level\":0,\"baseValue\":320,\"greatMult\":1,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"painBuff\":false,\"unyieldingUsed\":false,\"peakValue\":320,\"peakLevel\":0,\"source\":0,\"lane\":1,\"familyBranch\":0,\"family\":0,\"onAltar\":false,\"inherited\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0},{\"id\":3,\"level\":0,\"baseValue\":320,\"greatMult\":1,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"painBuff\":false,\"unyieldingUsed\":false,\"peakValue\":320,\"peakLevel\":0,\"source\":0,\"lane\":0,\"familyBranch\":1,\"family\":0,\"onAltar\":false,\"inherited\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0}],\"items\":{\"dragon_scale\":1,\"regret_clock\":0,\"cool_stardust\":0},\"dragonsPardonUsed\":false,\"extraRelicSlots\":0,\"crystalBallCharges\":0,\"crystalBallReveal\":-1,\"crystalBallSig\":\"\",\"crystalBallSwordId\":0,\"frenziesEntered\":2,\"endlessTributesMet\":1,\"ghostActive\":true,\"ghostDisplaySlots\":4,\"ghostTicketBought\":false,\"ghostStock\":{\"dragon_scale\":2},\"ghostOffers\":[\"dragon_scale\"],\"shopSeenToday\":{},\"unlockedRelics\":[],\"boss\":{\"active\":false,\"victory\":false,\"defeat\":false,\"hp\":0,\"maxHp\":0,\"playerHp\":0,\"playerMaxHp\":0,\"shield\":0,\"dragonAtkTimer\":0,\"timeLeft\":0,\"swordId\":0,\"ultCooldown\":0,\"slashes\":0,\"totalDamage\":0}}";
                var engOld = new ForgeEngine(new SystemRng(404));
                bool oldOk = engOld.LoadFromJson(oldMainSaveJson);
                Check(oldOk, "P0-1 old-save compat: authentic main a88a76b save loads without error");
                Check(engOld.State.Day == 3 && engOld.State.Gold == 2500 && engOld.State.Swords.Count == 3,
                    "P0-1 old-save compat: core fields (Day=3, Gold=2500, Swords=3) preserved");
                Check(engOld.State.Swords[0].Level == 2 && engOld.State.Swords[0].StoredGreatLevels == 1,
                    "P0-1 old-save compat: legacy painBuff=true maps to StoredGreatLevels=1");
                Check(engOld.State.Swords[0].ValueMult == 1.0 && engOld.State.Swords[0].FlatBonusValue == 0.0
                      && engOld.State.Swords[0].LastOutcome == StrikeOutcome.Maintain,
                    "P0-1 old-save compat: missing Sword fields get sensible defaults");
                Check(engOld.State.Stats.FrenziesEntered == 2 && engOld.State.Stats.EndlessTributesMet == 1
                      && engOld.State.Stats.TotalStrikes == 0,
                    "P0-1 old-save compat: legacy root stats preserved and missing RunStats default to 0");
                Check(engOld.State.GhostMerchant.Active && engOld.State.GhostMerchant.Offers.Count == 1
                      && engOld.State.PendingShatter == null && engOld.State.PrevStrikeSnapshot == null
                      && engOld.State.Frenzy != null && !engOld.State.Frenzy.Active,
                    "P0-1 old-save compat: ghost merchant preserved and missing nested states default cleanly");
            }

            // ---- P0-2: Ghost Merchant Special Sword Value (grades.json specialSwordValue +0..+30 & Save Round-Trip) ----
            {
                long[] specialSwordValue = {
                    640, 960, 1440, 2160, 3240, 4860, 7290, 10935, 16403, 24604,
                    36906, 55358, 83038, 124556, 186835, 280252, 420378, 630567, 945851, 1418776,
                    2128164, 3192246, 4788370, 7182555, 10773832, 16160748, 24241122, 36361682, 54542524, 81813785,
                    122720678
                };
                for (int lv = 0; lv <= 30; lv++)
                {
                    var engM = new ForgeEngine(new SystemRng(500 + lv));
                    engM.StartNewRun();
                    var ms = engM.SpawnNewSword(lv, null, SwordSource.Merchant);
                    long val = engM.GetSwordValue(ms);
                    Check(ms.BaseValue == 640 && Math.Abs(ms.ValueMult - 1.0) < 1e-9 && val == specialSwordValue[lv],
                        $"P0-2 merchant sword +{lv}: expected {specialSwordValue[lv]}G, got {val}G (base={ms.BaseValue}, mult={ms.ValueMult})");

                    string json = engM.SaveToJson();
                    var engM2 = new ForgeEngine(new SystemRng(600 + lv));
                    bool ok = engM2.LoadFromJson(json);
                    var ms2 = engM2.State.Swords.Find(x => x.Id == ms.Id);
                    long val2 = ms2 != null ? engM2.GetSwordValue(ms2) : -1;
                    Check(ok && ms2 != null && val2 == specialSwordValue[lv],
                        $"P0-2 merchant sword +{lv} after save/load: expected {specialSwordValue[lv]}G, got {val2}G");
                }

                // BuyGhostItemById("merchant_sword") + underworld_regular_pass free sword + ValueMult relic stacking
                var engBuy = new ForgeEngine(new SystemRng(777));
                engBuy.StartNewRun();
                engBuy.State.Day = 3;
                engBuy.State.Gold = 50000;
                engBuy.State.Relics.Add("underworld_regular_pass");
                engBuy.State.Relics.Add("double_knot");
                engBuy.State.GhostMerchant.Active = true;
                engBuy.State.GhostMerchant.Offers.Add("merchant_sword");
                engBuy.State.GhostMerchant.Stock["merchant_sword"] = 3;
                int beforeCount = engBuy.State.Swords.Count;
                Check(engBuy.BuyGhostItemById("merchant_sword").Ok, "P0-2 BuyGhostItem(merchant_sword) #1 ok");
                var bought1 = engBuy.State.Swords[engBuy.State.Swords.Count - 1];
                Check(engBuy.GetSwordValue(bought1) == 640 && bought1.BaseValue == 640 && Math.Abs(bought1.ValueMult - 1.0) < 1e-9,
                    $"P0-2 bought +0 merchant_sword == 640G (actual={engBuy.GetSwordValue(bought1)}G)");

                // Verify save/load keeps 640G
                var engBuyLoaded = new ForgeEngine(new SystemRng(778));
                Check(engBuyLoaded.LoadFromJson(engBuy.SaveToJson())
                      && engBuyLoaded.GetSwordValue(engBuyLoaded.State.Swords[engBuyLoaded.State.Swords.Count - 1]) == 640,
                    "P0-2 bought +0 merchant_sword stays 640G after save/load");

                // 2nd purchase triggers underworld_regular_pass free 3rd merchant sword, also 640G
                Check(engBuy.BuyGhostItemById("merchant_sword").Ok && engBuy.State.Swords.Count == beforeCount + 3,
                    "P0-2 regular pass grants free 3rd merchant sword");
                var freeSw = engBuy.State.Swords[engBuy.State.Swords.Count - 1];
                Check(engBuy.GetSwordValue(freeSw) == 640 && Math.Abs(freeSw.ValueMult - 1.0) < 1e-9,
                    $"P0-2 regular pass free merchant_sword == 640G (actual={engBuy.GetSwordValue(freeSw)}G)");

                // Verify ValueMult relic (double_knot: 2 consecutive successes -> x1.15) stacks cleanly on 640 base
                engBuy.SelectSword(bought1.Id);
                engBuy.StrikeSword(forcedRoll: 600); // Success #1 (+1)
                engBuy.StrikeSword(forcedRoll: 600); // Success #2 (+2, ValueMult *= 1.15)
                long expectedStacked = (long)Math.Round(640 * Math.Pow(1.5, bought1.Level) * 1.15, MidpointRounding.AwayFromZero);
                Check(Math.Abs(bought1.ValueMult - 1.15) < 1e-9 && engBuy.GetSwordValue(bought1) == expectedStacked,
                    $"P0-2 double_knot ValueMult stacks cleanly on merchant sword (mult={bought1.ValueMult}, val={engBuy.GetSwordValue(bought1)}G, expected={expectedStacked}G)");

                // ---- P0-2 Save Migration: 3 formats (a88a76b old save, PR #9 unversioned with valueMult, new saveVersion=2) ----
                // 1) a88a76b old save (no saveVersion, no valueMult): keep existing handling
                {
                    const string a88Save = "{\"day\":4,\"phase\":0,\"gold\":3000,\"dragonRage\":0,\"nextSwordId\":3,\"selectedSwordId\":1,\"vendingSwordCoins\":0,\"rerollsToday\":0,\"chaliceTributeToday\":0,\"giantSpineCharge\":0,\"giantSpineShields\":0,\"wireSheathUsedToday\":false,\"twinCountToday\":0,\"smithWillLeft\":2,\"pendingInheritLevel\":0,\"dragonDefeated\":false,\"endlessMode\":false,\"gameOver\":false,\"adRageForgiveUsedInRun\":false,\"relics\":[],\"starterRelics\":[],\"shopRelics\":[],\"swords\":[{\"id\":1,\"level\":0,\"baseValue\":640,\"greatMult\":1,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"painBuff\":false,\"unyieldingUsed\":false,\"peakValue\":640,\"peakLevel\":0,\"source\":1,\"lane\":255,\"familyBranch\":1,\"family\":21,\"onAltar\":false,\"inherited\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0},{\"id\":2,\"level\":8,\"baseValue\":640,\"greatMult\":1,\"strikes\":8,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"painBuff\":false,\"unyieldingUsed\":false,\"peakValue\":16403,\"peakLevel\":8,\"source\":1,\"lane\":255,\"familyBranch\":0,\"family\":20,\"onAltar\":false,\"inherited\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0}],\"items\":{\"dragon_scale\":0,\"regret_clock\":0,\"cool_stardust\":0},\"dragonsPardonUsed\":false,\"extraRelicSlots\":0,\"crystalBallCharges\":0,\"crystalBallReveal\":-1,\"crystalBallSig\":\"\",\"crystalBallSwordId\":0,\"frenziesEntered\":0,\"endlessTributesMet\":0,\"ghostActive\":false,\"ghostDisplaySlots\":4,\"ghostTicketBought\":false,\"ghostStock\":{},\"ghostOffers\":[],\"shopSeenToday\":{},\"unlockedRelics\":[],\"boss\":{\"active\":false,\"victory\":false,\"defeat\":false,\"hp\":0,\"maxHp\":0,\"playerHp\":0,\"playerMaxHp\":0,\"shield\":0,\"dragonAtkTimer\":0,\"timeLeft\":0,\"swordId\":0,\"ultCooldown\":0,\"slashes\":0,\"totalDamage\":0}}";
                    var engA88 = new ForgeEngine(new SystemRng(801));
                    Check(engA88.LoadFromJson(a88Save), "P0-2 migration (a88a76b): loads cleanly");
                    var a0 = engA88.State.Swords.Find(x => x.Id == 1);
                    var a8 = engA88.State.Swords.Find(x => x.Id == 2);
                    Check(a0 != null && Math.Abs(a0.ValueMult - 1.0) < 1e-9 && engA88.GetSwordValue(a0) == 640 && a0.PeakValue == 640,
                        $"P0-2 migration (a88a76b): +0 merchant sword == 640G, peak == 640G (actual={a0?.PeakValue})");
                    Check(a8 != null && Math.Abs(a8.ValueMult - 1.0) < 1e-9 && engA88.GetSwordValue(a8) == 16403 && a8.PeakValue == 16403,
                        $"P0-2 migration (a88a76b): +8 merchant sword == 16403G, peak == 16403G (actual={a8?.PeakValue})");
                }

                // 2) PR #9 format (authentic 85e25e0 SaveToJson: valueMult present, no saveVersion)
                {
                    const string pr9Save = "{\"day\":5,\"phase\":0,\"gold\":12000,\"dragonRage\":0,\"nextSwordId\":8,\"selectedSwordId\":1,\"vendingSwordCoins\":0,\"rerollsToday\":0,\"adRerollUsedToday\":false,\"adRescueUsedToday\":false,\"adRageForgiveUsedInRun\":false,\"chaliceTributeToday\":0,\"giantSpineCharge\":0,\"giantSpineShields\":0,\"wireSheathUsedToday\":false,\"twinCountToday\":0,\"wornVoucherRerollsLeft\":0,\"collectorsHookUsedToday\":0,\"extraSwordsTomorrow\":0,\"undertakerLedgerExtra\":0,\"dragonsPardonUsed\":false,\"ossuaryTicketDamage\":0,\"ossuaryTicketMaintain\":0,\"ossuaryTicketSuccess\":0,\"ossuaryTicketGreat\":0,\"fateKnifeRemoved\":0,\"merchantExtraOffers\":0,\"extraRelicSlots\":0,\"ghostTicketBought\":false,\"royalChangeCredit\":0,\"taxTallyCredits\":0,\"chrysalisDaysLeft\":0,\"twoFacedAltarBreak\":false,\"pendingTwoFacedForce\":false,\"crystalBallCharges\":0,\"crystalBallReveal\":-1,\"crystalBallSig\":\"\",\"crystalBallSwordId\":0,\"splitTwinMirrorCount\":0,\"lastRelicValueBonus\":0,\"smithWillLeft\":2,\"pendingInheritLevel\":0,\"pendingInheritPips\":0,\"pendingDawnBreakLevels\":0,\"pendingHungryMolar\":false,\"twinMoldUsedToday\":false,\"mirrorAnvilUsedRun\":false,\"dragonDefeated\":false,\"endlessMode\":false,\"gameOver\":false,\"relics\":[\"double_knot\"],\"starterRelics\":[\"black_knot\",\"worn_whetstone\",\"undertakers_chalice\"],\"shopRelics\":[],\"swords\":[{\"id\":1,\"level\":0,\"peakLevel\":0,\"baseValue\":320,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":2.2999999999999998,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":736,\"onAltar\":false,\"inherited\":false,\"source\":0,\"lane\":2,\"familyBranch\":1,\"family\":0},{\"id\":2,\"level\":0,\"peakLevel\":0,\"baseValue\":320,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":1,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":320,\"onAltar\":false,\"inherited\":false,\"source\":0,\"lane\":0,\"familyBranch\":0,\"family\":0},{\"id\":3,\"level\":0,\"peakLevel\":0,\"baseValue\":320,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":1,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":320,\"onAltar\":false,\"inherited\":false,\"source\":0,\"lane\":1,\"familyBranch\":1,\"family\":0},{\"id\":4,\"level\":0,\"peakLevel\":0,\"baseValue\":640,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":2,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":1280,\"onAltar\":false,\"inherited\":false,\"source\":1,\"lane\":255,\"familyBranch\":1,\"family\":21},{\"id\":5,\"level\":8,\"peakLevel\":8,\"baseValue\":640,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":2,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":32805,\"onAltar\":false,\"inherited\":false,\"source\":1,\"lane\":255,\"familyBranch\":0,\"family\":20},{\"id\":6,\"level\":0,\"peakLevel\":0,\"baseValue\":640,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":2.2999999999999998,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":1472,\"onAltar\":false,\"inherited\":false,\"source\":1,\"lane\":255,\"familyBranch\":1,\"family\":22},{\"id\":7,\"level\":8,\"peakLevel\":8,\"baseValue\":640,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":2.2999999999999998,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":37726,\"onAltar\":false,\"inherited\":false,\"source\":1,\"lane\":255,\"familyBranch\":1,\"family\":21}],\"items\":{\"dragon_scale\":0,\"regret_clock\":0,\"cool_stardust\":0},\"stats\":{\"totalStrikes\":0,\"totalGreat\":0,\"totalShatters\":0,\"maxSwordLevel\":8,\"maxSwordValue\":32805,\"tributesMet\":0,\"frenziesEntered\":0,\"endlessTributesMet\":0},\"frenzy\":{\"active\":false,\"swordId\":0,\"timeLeft\":0,\"duration\":0,\"tookDamage\":false,\"strikesInFrenzy\":0},\"ghostActive\":false,\"ghostDisplaySlots\":4,\"ghostStock\":{},\"ghostOffers\":[],\"shopSeenToday\":{},\"unlockedRelics\":[],\"boss\":{\"active\":false,\"victory\":false,\"defeat\":false,\"hp\":0,\"maxHp\":0,\"playerHp\":0,\"playerMaxHp\":0,\"shield\":0,\"dragonAtkTimer\":0,\"timeLeft\":0,\"swordId\":0,\"ultCooldown\":0,\"slashes\":0,\"totalDamage\":0},\"pendingShatter\":null,\"prevStrikeSnapshot\":null}";
                    var engPr9 = new ForgeEngine(new SystemRng(802));
                    Check(engPr9.LoadFromJson(pr9Save), "P0-2 migration (PR #9): loads cleanly");
                    var ord = engPr9.State.Swords.Find(x => x.Id == 1);
                    var m0 = engPr9.State.Swords.Find(x => x.Id == 4);
                    var m8 = engPr9.State.Swords.Find(x => x.Id == 5);
                    var m0dk = engPr9.State.Swords.Find(x => x.Id == 6);
                    var m8dk = engPr9.State.Swords.Find(x => x.Id == 7);
                    Check(ord != null && Math.Abs(ord.ValueMult - 2.3) < 1e-9 && engPr9.GetSwordValue(ord) == 736 && ord.PeakValue == 736,
                        $"P0-2 migration (PR #9): ordinary sword with ValueMult=2.3 NOT halved (mult={ord?.ValueMult}, val={engPr9.GetSwordValue(ord)}, peak={ord?.PeakValue})");
                    Check(m0 != null && Math.Abs(m0.ValueMult - 1.0) < 1e-9 && engPr9.GetSwordValue(m0) == 640 && m0.PeakValue == 640,
                        $"P0-2 migration (PR #9): +0 merchant sword -> 640G, peak 640G (mult={m0?.ValueMult}, val={engPr9.GetSwordValue(m0)}, peak={m0?.PeakValue})");
                    Check(m8 != null && Math.Abs(m8.ValueMult - 1.0) < 1e-9 && engPr9.GetSwordValue(m8) == 16403 && m8.PeakValue == 16403,
                        $"P0-2 migration (PR #9): +8 merchant sword -> 16403G, peak 16403G (mult={m8?.ValueMult}, val={engPr9.GetSwordValue(m8)}, peak={m8?.PeakValue})");
                    Check(m0dk != null && Math.Abs(m0dk.ValueMult - 1.15) < 1e-9 && engPr9.GetSwordValue(m0dk) == 736 && m0dk.PeakValue == 736,
                        $"P0-2 migration (PR #9): +0 merchant + double_knot -> 736G, peak 736G (mult={m0dk?.ValueMult}, val={engPr9.GetSwordValue(m0dk)}, peak={m0dk?.PeakValue})");
                    Check(m8dk != null && Math.Abs(m8dk.ValueMult - 1.15) < 1e-9 && engPr9.GetSwordValue(m8dk) == 18863 && m8dk.PeakValue == 18863,
                        $"P0-2 migration (PR #9): +8 merchant + double_knot -> 18863G, peak 18863G (mult={m8dk?.ValueMult}, val={engPr9.GetSwordValue(m8dk)}, peak={m8dk?.PeakValue})");

                    // 3) New versioned format (saveVersion=2): re-saving migrated state writes saveVersion=2 and loads without re-halving
                    // Also verify a versioned merchant sword with relic-stacked ValueMult > 2.0 (2.3) is NOT halved on reload!
                    var mStacked = engPr9.SpawnNewSword(8, null, SwordSource.Merchant);
                    mStacked.ValueMult = 2.3;
                    mStacked.PeakValue = engPr9.GetSwordValue(mStacked);
                    string v2Json = engPr9.SaveToJson();
                    Check(v2Json.Contains("\"saveVersion\":2"), "P0-2 migration (v2): SaveToJson writes saveVersion=2");
                    var engV2 = new ForgeEngine(new SystemRng(803));
                    Check(engV2.LoadFromJson(v2Json), "P0-2 migration (v2): loads cleanly");
                    var v2m0 = engV2.State.Swords.Find(x => x.Id == 4);
                    var v2m8 = engV2.State.Swords.Find(x => x.Id == 5);
                    var v2m0dk = engV2.State.Swords.Find(x => x.Id == 6);
                    var v2m8dk = engV2.State.Swords.Find(x => x.Id == 7);
                    var v2st = engV2.State.Swords.Find(x => x.Id == mStacked.Id);
                    Check(v2m0 != null && engV2.GetSwordValue(v2m0) == 640 && v2m0.PeakValue == 640
                          && v2m8 != null && engV2.GetSwordValue(v2m8) == 16403 && v2m8.PeakValue == 16403
                          && v2m0dk != null && engV2.GetSwordValue(v2m0dk) == 736 && v2m0dk.PeakValue == 736
                          && v2m8dk != null && engV2.GetSwordValue(v2m8dk) == 18863 && v2m8dk.PeakValue == 18863,
                        "P0-2 migration (v2): +0/+8 merchant swords (with & without double_knot) and peakValue unchanged after v2 reload");
                    Check(v2st != null && Math.Abs(v2st.ValueMult - 2.3) < 1e-9 && engV2.GetSwordValue(v2st) == 37726 && v2st.PeakValue == 37726,
                        $"P0-2 migration (v2): versioned merchant sword with relic-stacked ValueMult=2.3 NOT halved (mult={v2st?.ValueMult}, val={engV2.GetSwordValue(v2st)}, peak={v2st?.PeakValue})");
                }
            }

            // Ghost merchant unlock days: independent expected table from the original merchant data.
            {
                string[] ids = { "dragon_scale", "regret_clock", "cool_stardust", "basic_iron_sword", "merchant_sword",
                                 "ticket_damage", "ticket_hold", "ticket_success", "ticket_great", "credit_stand" };
                int[] days = { 3, 3, 6, 3, 3, 6, 6, 6, 6, 18 };
                var advance = typeof(ForgeEngine).GetMethod("AdvanceToNextDay", BindingFlags.Instance | BindingFlags.NonPublic);
                var counts = new int[31, 10];
                int early = 0, unknown = 0;
                Check(ForgeData.GhostItems.Length == ids.Length, "UNLOCK merchant pool size");
                for (int i = 0; i < ids.Length; i++)
                {
                    var def = ForgeData.GetGhostItem(ids[i]);
                    Check(def != null && def.UnlockDay == days[i], "UNLOCK definition " + ids[i]);
                }
                for (int seed = 1; seed <= 30; seed++)
                {
                    var e = MakeEngine(seed);
                    if (seed % 2 == 0) e.State.Relics.Add("wandering_ghosts_ledger");
                    for (int day = 1; day <= 30; day++)
                    {
                        if (day > 1)
                        {
                            if (day > 24) { e.State.DragonDefeated = true; e.State.EndlessMode = true; }
                            advance.Invoke(e, null);
                        }
                        foreach (string id in e.State.GhostMerchant.Offers)
                        {
                            int i = Array.IndexOf(ids, id);
                            if (i < 0) { unknown++; continue; }
                            counts[day, i]++;
                            if (day < days[i]) early++;
                        }
                    }
                }
                Check(early == 0 && unknown == 0, "UNLOCK days 1-30, 30 seeds: no early or unknown items");
                for (int i = 0; i < ids.Length; i++)
                {
                    int after = 0;
                    for (int day = days[i] + 1; day <= 30; day++) after += counts[day, i];
                    Check(counts[days[i], i] > 0 && after > 0, "UNLOCK appears on and after unlock day: " + ids[i]);
                }

                var locked = MakeEngine(9);
                locked.State.Day = 3;
                locked.State.Gold = 1000000000L;
                locked.State.GhostMerchant.Active = true;
                locked.State.GhostMerchant.Offers = new List<string> { "dragon_scale", "cool_stardust", "ticket_hold", "credit_stand" };
                locked.State.GhostMerchant.Stock = new Dictionary<string, int>
                {
                    { "dragon_scale", 1 }, { "cool_stardust", 1 }, { "ticket_hold", 1 }, { "credit_stand", 1 }
                };
                locked.State.Items["cool_stardust"] = 2;
                foreach (string id in new[] { "cool_stardust", "ticket_hold", "credit_stand" })
                    Check(!locked.BuyGhostItemById(id).Ok && locked.State.Gold == 1000000000L && locked.State.GhostMerchant.Stock[id] == 1,
                          "UNLOCK purchase rejected before unlock: " + id);
                var loaded = MakeEngine(10);
                Check(loaded.LoadFromJson(locked.SaveToJson())
                      && loaded.State.GhostMerchant.Offers.Count == 1
                      && loaded.State.GhostMerchant.Offers[0] == "dragon_scale"
                      && loaded.State.GhostMerchant.Stock.Count == 1
                      && loaded.State.Items["cool_stardust"] == 2,
                      "UNLOCK loading removes premature merchant stock but preserves purchased inventory");
            }

            TestSaveMigrationLeftovers();

            Console.WriteLine($"ForgeTax.Core Tests: {_passed} passed, {_failed} failed");
            return _failed == 0 ? 0 : 1;
        }

        private static bool IsSerializedField(FieldInfo f)
        {
            if (f.IsStatic || f.IsInitOnly || f.IsLiteral) return false;
            if (f.IsDefined(typeof(NonSerializedAttribute), true)) return false;
            if (f.IsPublic) return true;
            foreach (var attr in f.GetCustomAttributes(true))
            {
                if (attr.GetType().Name == "SerializeField") return true;
            }
            return false;
        }

        private static void PopulateNonDefaultRecursive(object obj, ref int seed, string path)
        {
            if (obj == null) return;
            var type = obj.GetType();
            object fresh = null;
            try { fresh = Activator.CreateInstance(type); } catch { }

            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < fields.Length; i++)
            {
                var f = fields[i];
                if (!IsSerializedField(f)) continue;
                var ft = f.FieldType;
                object defVal = fresh != null ? f.GetValue(fresh) : null;
                string fPath = path + "." + f.Name;

                if (ft == typeof(bool))
                {
                    bool defBool = defVal is bool b && b;
                    f.SetValue(obj, !defBool);
                }
                else if (ft == typeof(int))
                {
                    int defInt = defVal is int iv ? iv : 0;
                    int val = 10 + (seed++);
                    if (val == defInt) val += 7;
                    f.SetValue(obj, val);
                }
                else if (ft == typeof(long))
                {
                    long val = 100000L + (seed++) * 137L;
                    f.SetValue(obj, val);
                }
                else if (ft == typeof(double))
                {
                    double val = 1.125 + (seed++) * 0.37125;
                    f.SetValue(obj, val);
                }
                else if (ft == typeof(float))
                {
                    float val = 2.25f + (seed++) * 0.1375f;
                    f.SetValue(obj, val);
                }
                else if (ft == typeof(string))
                {
                    f.SetValue(obj, "probe_str_" + (seed++));
                }
                else if (ft.IsEnum)
                {
                    var values = Enum.GetValues(ft);
                    object chosen = values.GetValue(0);
                    for (int e = 0; e < values.Length; e++)
                    {
                        var cand = values.GetValue(e);
                        if (!Equals(cand, defVal)) { chosen = cand; break; }
                    }
                    f.SetValue(obj, chosen);
                }
                else if (ft == typeof(List<string>))
                {
                    var list = new List<string>();
                    if (f.Name == "StarterRelicChoices")
                    {
                        // SanitizeStarterRelicChoices filters to valid distinct relic IDs
                        list.Add("iron_comb");
                        list.Add("worn_whetstone");
                        list.Add("thorn_weight");
                    }
                    else
                    {
                        list.Add("s_" + (seed++));
                        list.Add("s_" + (seed++));
                    }
                    f.SetValue(obj, list);
                }
                else if (ft == typeof(Dictionary<string, int>))
                {
                    var dict = new Dictionary<string, int>();
                    dict["k_" + (seed++)] = 10 + (seed++);
                    dict["k_" + (seed++)] = 20 + (seed++);
                    f.SetValue(obj, dict);
                }
                else if (ft.IsGenericType && ft.GetGenericTypeDefinition() == typeof(List<>))
                {
                    var elemType = ft.GetGenericArguments()[0];
                    var list = (System.Collections.IList)Activator.CreateInstance(ft);
                    int count = elemType == typeof(Sword) ? 2 : 1;
                    for (int k = 0; k < count; k++)
                    {
                        var elem = Activator.CreateInstance(elemType);
                        PopulateNonDefaultRecursive(elem, ref seed, fPath + "[" + k + "]");
                        list.Add(elem);
                    }
                    f.SetValue(obj, list);
                }
                else if (!ft.IsPrimitive && !ft.IsArray)
                {
                    var nested = f.GetValue(obj) ?? Activator.CreateInstance(ft);
                    PopulateNonDefaultRecursive(nested, ref seed, fPath);
                    f.SetValue(obj, nested);
                }
                else
                {
                    throw new InvalidOperationException("Unhandled field type in reflection probe: " + fPath + " (" + ft.FullName + ")");
                }
            }
        }

        private static void CompareFieldsRecursive(object expected, object actual, string path, List<string> mismatches, ref int fieldsChecked)
        {
            if (expected == null && actual == null) return;
            if (expected == null || actual == null)
            {
                mismatches.Add($"{path}: expected={(expected == null ? "null" : "non-null")}, actual={(actual == null ? "null" : "non-null")}");
                return;
            }
            var type = expected.GetType();
            if (type == typeof(double))
            {
                double a = (double)expected, b = (double)actual;
                if (Math.Abs(a - b) > 1e-12) mismatches.Add($"{path}: expected={a}, actual={b}");
                return;
            }
            if (type == typeof(float))
            {
                float a = (float)expected, b = (float)actual;
                if (Math.Abs(a - b) > 1e-5f) mismatches.Add($"{path}: expected={a}, actual={b}");
                return;
            }
            if (type.IsPrimitive || type.IsEnum || type == typeof(string))
            {
                if (!Equals(expected, actual)) mismatches.Add($"{path}: expected={expected}, actual={actual}");
                return;
            }
            if (expected is System.Collections.IList eList && actual is System.Collections.IList aList)
            {
                if (eList.Count != aList.Count)
                {
                    mismatches.Add($"{path}.Count: expected={eList.Count}, actual={aList.Count}");
                    return;
                }
                for (int i = 0; i < eList.Count; i++)
                    CompareFieldsRecursive(eList[i], aList[i], $"{path}[{i}]", mismatches, ref fieldsChecked);
                return;
            }
            if (expected is System.Collections.IDictionary eDict && actual is System.Collections.IDictionary aDict)
            {
                if (eDict.Count != aDict.Count)
                {
                    mismatches.Add($"{path}.Count: expected={eDict.Count}, actual={aDict.Count}");
                    return;
                }
                foreach (System.Collections.DictionaryEntry kv in eDict)
                {
                    if (!aDict.Contains(kv.Key))
                        mismatches.Add($"{path}[{kv.Key}]: missing in actual");
                    else
                        CompareFieldsRecursive(kv.Value, aDict[kv.Key], $"{path}[{kv.Key}]", mismatches, ref fieldsChecked);
                }
                return;
            }
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < fields.Length; i++)
            {
                var f = fields[i];
                if (!IsSerializedField(f)) continue;
                fieldsChecked++;
                CompareFieldsRecursive(f.GetValue(expected), f.GetValue(actual), path + "." + f.Name, mismatches, ref fieldsChecked);
            }
        }

        private static void TestSaveMigrationLeftovers()
        {
            // 1. a88a76b-era save (no saveVersion AND no valueMult key): PeakValue on Merchant swords was doubled
            string a88Json = "{"
                + "\"day\":3,\"gold\":500,\"nextSwordId\":5,\"selectedSwordId\":2,"
                + "\"swords\":["
                + "{\"id\":1,\"level\":5,\"peakLevel\":5,\"baseValue\":320,\"peakValue\":2430,\"source\":0,\"lane\":1,\"family\":0},"
                + "{\"id\":2,\"level\":8,\"peakLevel\":8,\"baseValue\":640,\"peakValue\":32805,\"source\":1,\"lane\":0,\"family\":7},"
                + "{\"id\":3,\"level\":5,\"peakLevel\":8,\"baseValue\":640,\"peakValue\":32805,\"source\":1,\"lane\":0,\"family\":8}"
                + "]}";
            var e1 = new ForgeEngine();
            Check(e1.LoadFromJson(a88Json), "a88a76b save loads");
            Check(e1.State.Swords[0].PeakValue == 2430, "a88a76b delivered +5 peak untouched (2430)");
            Check(Math.Abs(e1.State.Swords[1].ValueMult - 1.0) < 1e-9, "a88a76b merchant +8 ValueMult stays 1.0");
            Check(e1.State.Swords[1].PeakValue == 16403, $"a88a76b merchant +8 PeakValue 32805->16403 (got {e1.State.Swords[1].PeakValue})");
            Check(e1.State.Swords[2].PeakValue == 16403, $"a88a76b down-leveled merchant (+8->+5) PeakValue 32805->16403 (got {e1.State.Swords[2].PeakValue})");
            string e1Resaved = e1.SaveToJson();
            Check(e1Resaved.Contains("\"saveVersion\":2"), "a88a76b re-save writes saveVersion=2");
            var e1Reload = new ForgeEngine();
            Check(e1Reload.LoadFromJson(e1Resaved), "a88a76b re-saved reloads");
            Check(e1Reload.State.Swords[1].PeakValue == 16403, "a88a76b re-load does NOT double-halve PeakValue");
            Check(Math.Abs(e1Reload.State.Swords[1].ValueMult - 1.0) < 1e-9, "a88a76b re-load keeps ValueMult=1.0");

            // 2. PR #9-format save (no saveVersion, HAS valueMult=2): PendingShatter.PeakValue + Stats.MaxSwordValue migrated
            string pr9ShatterJson = "{"
                + "\"day\":4,\"gold\":900,\"nextSwordId\":6,\"selectedSwordId\":1,"
                + "\"swords\":[{\"id\":1,\"level\":5,\"peakLevel\":5,\"baseValue\":320,\"valueMult\":1,\"peakValue\":2430,\"source\":0,\"lane\":1,\"family\":0}],"
                + "\"stats\":{\"maxSwordLevel\":8,\"maxSwordValue\":32805},"
                + "\"pendingShatter\":{\"swordId\":4,\"level\":8,\"peakValue\":32805,\"inFrenzy\":false},"
                + "\"prevStrikeSnapshot\":{\"selectedSwordId\":4,\"gold\":900,\"swords\":["
                + "{\"id\":4,\"level\":8,\"peakLevel\":8,\"baseValue\":640,\"valueMult\":2,\"peakValue\":32805,\"source\":1,\"lane\":0,\"family\":7}"
                + "]}}";
            var e2 = new ForgeEngine();
            Check(e2.LoadFromJson(pr9ShatterJson), "PR #9 pendingShatter save loads");
            Check(e2.State.PendingShatter != null && e2.State.PendingShatter.PeakValue == 16403, $"PR #9 PendingShatter.PeakValue 32805->16403 (got {e2.State.PendingShatter?.PeakValue})");
            Check(e2.State.Stats.MaxSwordValue == 16403, $"PR #9 Stats.MaxSwordValue 32805->16403 (got {e2.State.Stats.MaxSwordValue})");
            Check(e2.State.PrevStrikeSnapshot.Swords[0].PeakValue == 16403 && Math.Abs(e2.State.PrevStrikeSnapshot.Swords[0].ValueMult - 1.0) < 1e-9, "PR #9 PrevStrikeSnapshot merchant sword migrated cleanly");
            var e2Reload = new ForgeEngine();
            Check(e2Reload.LoadFromJson(e2.SaveToJson()), "PR #9 re-saved reloads");
            Check(e2Reload.State.PendingShatter.PeakValue == 16403 && e2Reload.State.Stats.MaxSwordValue == 16403, "PR #9 re-load does NOT double-halve PendingShatter or Stats.MaxSwordValue");

            // 3. Non-merchant higher Stats.MaxSwordValue is NOT halved even when a smaller merchant sword exists
            string nonMerchMaxJson = "{"
                + "\"day\":6,\"gold\":1200,\"nextSwordId\":5,\"selectedSwordId\":1,"
                + "\"swords\":["
                + "{\"id\":1,\"level\":10,\"peakLevel\":10,\"baseValue\":320,\"valueMult\":1,\"peakValue\":59049,\"source\":0,\"lane\":1,\"family\":0},"
                + "{\"id\":2,\"level\":3,\"peakLevel\":3,\"baseValue\":640,\"valueMult\":2,\"peakValue\":2700,\"source\":1,\"lane\":0,\"family\":7}"
                + "],"
                + "\"stats\":{\"maxSwordLevel\":10,\"maxSwordValue\":59049}}";
            var e3 = new ForgeEngine();
            Check(e3.LoadFromJson(nonMerchMaxJson), "non-merchant max save loads");
            Check(e3.State.Stats.MaxSwordValue == 59049, $"Higher non-merchant Stats.MaxSwordValue untouched (got {e3.State.Stats.MaxSwordValue})");
            Check(e3.State.Swords[1].PeakValue == 1350 && Math.Abs(e3.State.Swords[1].ValueMult - 1.0) < 1e-9, "Smaller merchant sword still migrated cleanly");
        }
    }
}
