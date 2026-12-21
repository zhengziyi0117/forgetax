using System;
using ForgeTax.Core;

namespace ForgeTax.Core.Tests
{
    internal static class ForgeCoreTests
    {
        private static int _passed;
        private static int _failed;

        private static void Assert(bool condition, string message)
        {
            if (condition)
            {
                _passed++;
            }
            else
            {
                _failed++;
                Console.Error.WriteLine("[FAIL] " + message);
            }
        }

        private static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (Equals(expected, actual))
            {
                _passed++;
            }
            else
            {
                _failed++;
                Console.Error.WriteLine($"[FAIL] {message} (expected={expected}, actual={actual})");
            }
        }

        public static int Main()
        {
            Test1_TicketTable31Rows();
            Test2_SwordValueAndGreatSuccess();
            Test3_PreheatShatterProtection();
            Test4_Frenzy10Strikes4Seconds();
            Test5_SwordAsCurrencyVendingMachine();
            Test6_Tribute24DaysRageGhostRegretClock();
            Test7_Day24DragonBossAndEndlessMode();
            Test8_JsonSaveAndLoadRoundtrip();

            Console.WriteLine($"ForgeTax.Core.Tests finished: {_passed} passed, {_failed} failed.");
            return _failed == 0 ? 0 : 1;
        }

        private static void Test1_TicketTable31Rows()
        {
            AssertEqual(31, ForgeData.BaseTicketTable.Length, "Ticket table must have 31 rows (+0..+30)");
            for (int lv = 0; lv < ForgeData.BaseTicketTable.Length; lv++)
            {
                var row = ForgeData.BaseTicketTable[lv];
                AssertEqual(1000, row.Total, $"Row +{lv} must sum to 1000");
            }

            // Spot-check verified rows from docs/forgetax_data.md (+0, +4, +5, +15, +30)
            var r0 = ForgeData.GetBaseTickets(0);
            Assert(r0.Destroy == 0 && r0.Damage == 143 && r0.Maintain == 238 && r0.Success == 524 && r0.GreatSuccess == 95, "Row +0 exact match");

            var r4 = ForgeData.GetBaseTickets(4);
            Assert(r4.Destroy == 248 && r4.Damage == 107 && r4.Maintain == 179 && r4.Success == 394 && r4.GreatSuccess == 72, "Row +4 exact match");

            var r5 = ForgeData.GetBaseTickets(5);
            Assert(r5.Destroy == 297 && r5.Damage == 101 && r5.Maintain == 167 && r5.Success == 368 && r5.GreatSuccess == 67, "Row +5 exact match");

            var r15 = ForgeData.GetBaseTickets(15);
            Assert(r15.Destroy == 545 && r15.Damage == 65 && r15.Maintain == 109 && r15.Success == 238 && r15.GreatSuccess == 43, "Row +15 exact match");

            var r30 = ForgeData.GetBaseTickets(30);
            Assert(r30.Destroy == 720 && r30.Damage == 40 && r30.Maintain == 67 && r30.Success == 147 && r30.GreatSuccess == 26, "Row +30 exact match");

            // Verified daily tribute milestones
            AssertEqual(24, ForgeData.DailyTributes.Length, "24-day tribute table");
            AssertEqual(1800L, ForgeData.GetTributeTarget(1), "Day 1 tribute = 1,800");
            AssertEqual(13200L, ForgeData.GetTributeTarget(8), "Day 8 tribute = 13,200");
            AssertEqual(400000L, ForgeData.GetTributeTarget(16), "Day 16 tribute = 400,000");
            AssertEqual(4000000L, ForgeData.GetTributeTarget(24), "Day 24 tribute = 4,000,000");
            Assert(ForgeData.Relics.Length >= 20, "At least 20 verified relics");
        }

        private static void Test2_SwordValueAndGreatSuccess()
        {
            var eng = new ForgeEngine(new SystemRng(42));
            eng.SelectStarterRelic(eng.State.StarterRelicChoices[0]);
            // Ensure no gilded_hilt skew for base check
            eng.State.Relics.Clear();

            var sw = eng.SpawnNewSword(0, 320);
            eng.SelectSword(sw.Id);
            AssertEqual(320L, eng.GetSwordValue(sw), "+0 base sword value = 320 G");

            // Force Success (roll=800 at +0: 0..142 dmg, 143..380 maint, 381..904 success)
            var r1 = eng.StrikeSword(forcedRoll: 800);
            Assert(r1.Ok && r1.Outcome == StrikeOutcome.Success, "Forced Success");
            AssertEqual(1, sw.Level, "Level +1 after Success");
            AssertEqual(480L, eng.GetSwordValue(sw), "+1 value = 320 * 1.5 = 480 G");

            // Force Great Success (roll=999)
            long beforeVal = eng.GetSwordValue(sw);
            var r2 = eng.StrikeSword(forcedRoll: 999);
            Assert(r2.Ok && r2.Outcome == StrikeOutcome.GreatSuccess, "Forced GreatSuccess");
            AssertEqual(3, sw.Level, "GreatSuccess adds +2 levels (1 -> 3)");
            AssertEqual((long)Math.Round(beforeVal * 2.5), eng.GetSwordValue(sw), "GreatSuccess multiplies value by 2.5x permanently (480 * 2.5 = 1200)");
        }

        private static void Test3_PreheatShatterProtection()
        {
            var eng = new ForgeEngine(new SystemRng(100));
            eng.SelectStarterRelic(eng.State.StarterRelicChoices[0]);
            eng.State.Relics.Clear();

            var sw = eng.GetSelectedSword();
            var pre = eng.PreheatSword();
            Assert(pre.Ok, "Unhammered +0 sword can be preheated");
            AssertEqual(3, sw.PreheatLeft, "Preheat grants 3 shatter-proof strikes");

            // Even if we boost level to +10, preheat guarantees 0% destroy
            sw.Level = 10;
            var probs = eng.GetEffectiveTickets(sw);
            AssertEqual(0, probs.Destroy, "Preheat sets Destroy tickets to 0");
            AssertEqual(1000, probs.Total, "Preheat probabilities still sum to 1000");

            // Roll 0 (would shatter normally at +10) -> must be Damage, NOT Destroy
            var s1 = eng.StrikeSword(forcedRoll: 0);
            Assert(s1.Ok && s1.Outcome == StrikeOutcome.Damage, "Roll 0 during Preheat is Damage, not Destroy");
            AssertEqual(2, sw.PreheatLeft, "Preheat counter decrements to 2");

            // Reject preheat on an already-hammered sword
            var sw2 = eng.SpawnNewSword(0);
            eng.SelectSword(sw2.Id);
            eng.StrikeSword(forcedRoll: 500);
            var pre2 = eng.PreheatSword();
            Assert(!pre2.Ok, "Already-hammered sword cannot be preheated");
        }

        private static void Test4_Frenzy10Strikes4Seconds()
        {
            var eng = new ForgeEngine(new SystemRng(200));
            eng.SelectStarterRelic(eng.State.StarterRelicChoices[0]);
            eng.State.Relics.Clear();

            var sw = eng.GetSelectedSword();
            for (int i = 0; i < 10; i++)
            {
                // Maintain roll to charge 10 pips safely
                var res = eng.StrikeSword(forcedRoll: 300);
                Assert(res.Ok, $"Charge strike {i + 1}");
            }
            AssertEqual(10, sw.FrenzyPips, "10 strikes fills Frenzy bar to 10 pips");
            Assert(!eng.State.Frenzy.Active, "Frenzy activates on the next strike after 10 pips");

            // 11th strike triggers 4.0s Frenzy and has 0% destroy even at +20
            sw.Level = 20;
            var frenzyHit = eng.StrikeSword(forcedRoll: 0);
            Assert(frenzyHit.Ok && frenzyHit.FrenzyJustStarted, "11th strike starts Frenzy");
            Assert(eng.State.Frenzy.Active, "Frenzy is active");
            Assert(Math.Abs(eng.State.Frenzy.Duration - 4.0f) < 0.001f, "Base Frenzy duration is 4.0s");
            AssertEqual(0, frenzyHit.Probabilities.Destroy, "Frenzy Destroy probability is 0%");
            Assert(frenzyHit.Outcome != StrikeOutcome.Destroy, "Sword cannot shatter during Frenzy");

            // Tick 3.9s -> still active; tick 0.2s -> ends
            Assert(!eng.TickFrenzy(3.9f), "Frenzy still active at 3.9s");
            Assert(eng.State.Frenzy.Active, "Frenzy active flag true at 3.9s");
            Assert(eng.TickFrenzy(0.2f), "Frenzy ends after 4.0s");
            Assert(!eng.State.Frenzy.Active, "Frenzy active flag false after 4.0s");
        }

        private static void Test5_SwordAsCurrencyVendingMachine()
        {
            var eng = new ForgeEngine(new SystemRng(300));
            AssertEqual(3, eng.State.StarterRelicChoices.Count, "Day 1 offers free 3-choose-1 starter relic");
            var pick = eng.SelectStarterRelic(eng.State.StarterRelicChoices[0]);
            Assert(pick.Ok && eng.State.Relics.Count == 1, "Starter relic equipped for free");

            // Give plenty of gold, 0 sword coins -> buying relic MUST FAIL (swords only, not gold!)
            eng.State.Gold = 99999;
            var buyFail = eng.BuyRelic(0);
            Assert(!buyFail.Ok, "Vending machine rejects gold when sword coins = 0");

            // Insert physical swords into vending machine
            int initialSwords = eng.State.Swords.Count;
            var slotRelic = ForgeData.GetRelic(eng.State.ShopRelics[0].RelicId);
            for (int i = 0; i < slotRelic.CostSwords; i++)
            {
                var ins = eng.InsertSwordToVendingMachine();
                Assert(ins.Ok, "Insert sword into vending machine succeeds");
            }
            AssertEqual(initialSwords - slotRelic.CostSwords, eng.State.Swords.Count, "Physical swords consumed");
            AssertEqual(slotRelic.CostSwords, eng.State.VendingSwordCoins, "Sword coin counter updated");

            var buyOk = eng.BuyRelic(0);
            Assert(buyOk.Ok, "Relic bought with sword coins");
            AssertEqual(2, eng.State.Relics.Count, "Relic added to inventory");
            AssertEqual(0, eng.State.VendingSwordCoins, "Sword coins spent");

            // Gold reroll works
            long goldBefore = eng.State.Gold;
            int rerollCost = eng.GetRerollCost();
            var reroll = eng.RerollRelics();
            Assert(reroll.Ok, "Gold reroll succeeds");
            AssertEqual(goldBefore - rerollCost, eng.State.Gold, "Gold deducted for reroll");
        }

        private static void Test6_Tribute24DaysRageGhostRegretClock()
        {
            var eng = new ForgeEngine(new SystemRng(400));
            eng.SelectStarterRelic(eng.State.StarterRelicChoices[0]);

            // Day 1 -> fail tribute -> Rage 1 -> Day 2
            var b1 = eng.RingTributeBell();
            Assert(b1.Ok && !b1.Passed && !b1.GameOver && b1.DragonRage == 1 && eng.State.Day == 2, "Day 1 miss -> Rage 1, Day 2");

            // Day 2 -> fail tribute -> Rage 2 -> Day 3 (Ghost Merchant arrives!)
            var b2 = eng.RingTributeBell();
            Assert(b2.Ok && !b2.Passed && !b2.GameOver && b2.DragonRage == 2 && eng.State.Day == 3, "Day 2 miss -> Rage 2, Day 3");
            Assert(eng.State.GhostMerchant.Active, "Ghost Merchant visits on Day 3");

            // Buy Regret Clock (index 1) from Ghost Merchant with Gold
            eng.State.Gold = 50000;
            var buyClock = eng.BuyGhostItem(1);
            Assert(buyClock.Ok, "Bought Regret Clock from Ghost Merchant");
            AssertEqual(1, eng.GetItemCount("regret_clock"), "Regret Clock in inventory");

            // Hammer sword, take damage, then undo with Regret Clock
            var sw = eng.GetSelectedSword();
            sw.Level = 5;
            var dmgRes = eng.StrikeSword(forcedRoll: 300); // At +5: 0..296 destroy, 297..397 damage
            Assert(dmgRes.Ok && dmgRes.Outcome == StrikeOutcome.Damage && sw.Level == 4, "Took Damage (+5 -> +4)");
            var undo = eng.UseRegretClock();
            Assert(undo.Ok, "Regret Clock undo succeeds");
            AssertEqual(5, eng.GetSelectedSword().Level, "Regret Clock restored sword level to +5");

            // Day 3 -> 3rd Dragon Rage -> Game Over!
            var b3 = eng.RingTributeBell();
            Assert(b3.Ok && !b3.Passed && b3.GameOver && b3.DragonRage == 3 && eng.State.Phase == GamePhase.GameOver, "3 Dragon Rage = Game Over");
        }

        private static void Test7_Day24DragonBossAndEndlessMode()
        {
            var eng = new ForgeEngine(new SystemRng(500));
            eng.SelectStarterRelic(eng.State.StarterRelicChoices[0]);

            // Jump to Day 24 with a +30 Ultimate Sword and a tribute sword >= 4,000,000 G
            eng.State.Day = 24;
            var tributeSword = eng.SpawnNewSword(25, 320); // ~8,080,374 G >= 4,000,000 G
            var ultSword = eng.SpawnNewSword(30, 320);     // +30 Ultimate Sword

            eng.SubmitSwordToTribute(tributeSword.Id, true);
            var bell = eng.RingTributeBell();
            Assert(bell.Ok && bell.Passed && bell.BossStarted, "Day 24 tribute met -> Dragon Boss starts");
            AssertEqual(GamePhase.DragonBoss, eng.State.Phase, "Phase is DragonBoss");
            AssertEqual(4000, eng.State.Boss.MaxHp, "Dragon HP = 4000");
            AssertEqual(1000, eng.State.Boss.PlayerMaxHp, "Player HP = 1000");

            // +30 sword unlocks ultimate attack (3x damage)
            eng.State.Boss.SwordId = ultSword.Id;
            var ult = eng.AttackDragonBoss(useUltimate: true);
            Assert(ult.Ok && ult.UsedUltimate && ult.Damage > 0, "+30 sword triggers Ultimate attack");

            // Slay dragon
            while (eng.State.Boss.Active)
            {
                eng.AttackDragonBoss(useUltimate: false);
            }
            Assert(eng.State.DragonDefeated && eng.State.Phase == GamePhase.Victory, "Dragon defeated -> Victory");

            // Enter Endless Mode (Day 25+)
            var endless = eng.StartEndlessMode();
            Assert(endless.Ok && eng.State.EndlessMode && eng.State.Day == 25 && eng.State.Phase == GamePhase.Endless, "Endless mode starts at Day 25");
        }

        private static void Test8_JsonSaveAndLoadRoundtrip()
        {
            var eng1 = new ForgeEngine(new SystemRng(600));
            eng1.SelectStarterRelic(eng1.State.StarterRelicChoices[0]);
            eng1.State.Gold = 12345;
            eng1.State.VendingSwordCoins = 2;
            eng1.GetSelectedSword().Level = 7;

            string json = eng1.SaveToJson();
            Assert(!string.IsNullOrEmpty(json) && json.StartsWith("{"), "SaveToJson produces valid JSON");

            var eng2 = new ForgeEngine(new SystemRng(999));
            bool loaded = eng2.LoadFromJson(json);
            Assert(loaded, "LoadFromJson succeeds");
            AssertEqual(12345L, eng2.State.Gold, "Gold preserved");
            AssertEqual(2, eng2.State.VendingSwordCoins, "VendingSwordCoins preserved");
            AssertEqual(7, eng2.GetSelectedSword().Level, "Sword level preserved");
            AssertEqual(eng1.State.Relics.Count, eng2.State.Relics.Count, "Relics preserved");
        }
    }
}
