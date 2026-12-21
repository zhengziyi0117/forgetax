using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ForgeTax.Core
{
    /// <summary>
    /// Pure C# deterministic-testable ForgeTax (铸剑纳贡) core engine.
    /// Zero UnityEngine dependency. Compiles standalone and inside Unity 2022.3 LTS.
    /// </summary>
    public sealed class ForgeEngine
    {
        private readonly IRng _rng;
        public RunState State { get; private set; }

        public ForgeEngine(IRng rng = null)
        {
            _rng = rng ?? new SystemRng();
            StartNewRun();
        }

        public void StartNewRun()
        {
            State = new RunState
            {
                Day = 1,
                Phase = GamePhase.Workshop,
                Gold = 0,
                DragonRage = 0,
                NextSwordId = 1,
                SelectedSwordId = 0,
                VendingSwordCoins = 0,
                RerollsToday = 0,
                SmithWillLeft = 2
            };

            State.Items["dragon_scale"] = 0;
            State.Items["regret_clock"] = 0;
            State.Items["cool_stardust"] = 0;

            DeliverMorningSwords(ForgeData.DailyMorningSwords);
            RollStarterRelics();
            RollRelicShop();
        }

        // -------------------- Queries & Relic Helpers --------------------

        public bool HasRelic(string id)
        {
            return State.Relics.Contains(id);
        }

        public int GetFrenzyRequiredPips()
        {
            return HasRelic("zealot_bellows") ? ForgeData.BaseFrenzyPips - 2 : ForgeData.BaseFrenzyPips;
        }

        public float GetFrenzyDuration()
        {
            return HasRelic("focus_censer") ? ForgeData.BaseFrenzyDuration + 1.5f : ForgeData.BaseFrenzyDuration;
        }

        public int GetPreheatStrikes()
        {
            return HasRelic("ember_armor") ? ForgeData.BasePreheatStrikes + 2 : ForgeData.BasePreheatStrikes;
        }

        public double GetValueMultiplier()
        {
            return HasRelic("royal_seal") ? ForgeData.RoyalSealValueMult : ForgeData.BaseValueMult;
        }

        public long GetSwordValue(Sword sword)
        {
            if (sword == null) return 0;
            double mult = GetValueMultiplier();
            double gMult = sword.GreatMult <= 0 ? 1.0 : sword.GreatMult;
            return (long)Math.Round(sword.BaseValue * Math.Pow(mult, sword.Level) * gMult);
        }

        public Sword GetSelectedSword()
        {
            if (State.Swords.Count == 0) return null;
            for (int i = 0; i < State.Swords.Count; i++)
            {
                if (State.Swords[i].Id == State.SelectedSwordId)
                {
                    return State.Swords[i];
                }
            }
            State.SelectedSwordId = State.Swords[0].Id;
            return State.Swords[0];
        }

        public Sword SelectSword(int swordId)
        {
            for (int i = 0; i < State.Swords.Count; i++)
            {
                if (State.Swords[i].Id == swordId)
                {
                    State.SelectedSwordId = swordId;
                    return State.Swords[i];
                }
            }
            return null;
        }

        public bool IsFrenzyActiveOn(Sword sword)
        {
            return sword != null && State.Frenzy.Active && State.Frenzy.SwordId == sword.Id;
        }

        public int GetRerollCost()
        {
            return 150 + State.RerollsToday * 100;
        }

        public int GetItemCount(string itemId)
        {
            return State.Items.TryGetValue(itemId, out int count) ? count : 0;
        }

        // -------------------- Sword Spawning --------------------

        public Sword SpawnNewSword(int level = 0, int? baseValueOverride = null)
        {
            int baseVal = baseValueOverride ?? (HasRelic("gilded_hilt")
                ? (int)Math.Round(ForgeData.BaseSwordValue * 1.5)
                : ForgeData.BaseSwordValue);

            int lv = Math.Max(0, level);
            bool inherited = false;
            if (lv == 0 && State.PendingInheritLevel > 0)
            {
                lv = State.PendingInheritLevel;
                State.PendingInheritLevel = 0;
                inherited = true;
            }

            var sword = new Sword
            {
                Id = State.NextSwordId++,
                Level = lv,
                BaseValue = baseVal,
                GreatMult = 1.0,
                Inherited = inherited
            };
            sword.PeakValue = GetSwordValue(sword);
            if (sword.Level > State.Stats.MaxSwordLevel) State.Stats.MaxSwordLevel = sword.Level;
            if (sword.PeakValue > State.Stats.MaxSwordValue) State.Stats.MaxSwordValue = sword.PeakValue;

            State.Swords.Add(sword);
            if (State.SelectedSwordId == 0 || GetSelectedSword() == null)
            {
                State.SelectedSwordId = sword.Id;
            }
            return sword;
        }

        private void DeliverMorningSwords(int count)
        {
            for (int i = 0; i < count; i++)
            {
                SpawnNewSword(0);
            }
        }

        private bool ApplyPendingInheritToExistingUnhammered()
        {
            if (State.PendingInheritLevel <= 0) return false;
            for (int i = 0; i < State.Swords.Count; i++)
            {
                var s = State.Swords[i];
                if (s.Strikes == 0 && !s.Inherited && s.Level == 0)
                {
                    s.Level = State.PendingInheritLevel;
                    s.Inherited = true;
                    s.PeakValue = Math.Max(s.PeakValue, GetSwordValue(s));
                    State.PendingInheritLevel = 0;
                    return true;
                }
            }
            return false;
        }

        // -------------------- Starter & Shop Relics --------------------

        private List<string> PickRandomRelics(int count, HashSet<string> excludeIds)
        {
            var pool = new List<RelicDef>();
            for (int i = 0; i < ForgeData.Relics.Length; i++)
            {
                var r = ForgeData.Relics[i];
                if (excludeIds == null || !excludeIds.Contains(r.Id))
                {
                    pool.Add(r);
                }
            }

            var chosen = new List<string>();
            while (chosen.Count < count && pool.Count > 0)
            {
                int idx = _rng.NextInt(pool.Count);
                chosen.Add(pool[idx].Id);
                pool.RemoveAt(idx);
            }
            return chosen;
        }

        private void RollStarterRelics()
        {
            var preferred = new[] { "ember_armor", "steady_anvil", "cracked_joint", "zealot_bellows", "ash_tax", "gilded_hilt" };
            var pool = new List<string>(preferred);
            State.StarterRelicChoices.Clear();
            while (State.StarterRelicChoices.Count < 3 && pool.Count > 0)
            {
                int idx = _rng.NextInt(pool.Count);
                State.StarterRelicChoices.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
        }

        private void RollRelicShop()
        {
            var exclude = new HashSet<string>(State.Relics);
            var ids = PickRandomRelics(3, exclude);
            State.ShopRelics.Clear();
            for (int i = 0; i < ids.Count; i++)
            {
                State.ShopRelics.Add(new ShopRelicSlot { RelicId = ids[i], Bought = false });
            }
        }

        public ActionResult SelectStarterRelic(string relicId)
        {
            if (State.StarterRelicChoices.Count == 0)
            {
                return ActionResult.Fail("当前没有可选初始遗物");
            }
            if (!State.StarterRelicChoices.Contains(relicId))
            {
                return ActionResult.Fail("无效的初始遗物");
            }

            if (!HasRelic(relicId))
            {
                State.Relics.Add(relicId);
            }
            State.StarterRelicChoices.Clear();
            RollRelicShop();
            return ActionResult.Success("已装备初始遗物：" + ForgeData.GetRelic(relicId)?.Name);
        }

        // -------------------- Effective 1000-Ticket Probabilities --------------------

        public EffectiveProbabilities GetEffectiveTickets(Sword sword = null)
        {
            var sw = sword ?? GetSelectedSword();
            if (sw == null)
            {
                return ToProb(ForgeData.ZeroShatterTickets);
            }

            bool shatterImmune = sw.PreheatLeft > 0 || IsFrenzyActiveOn(sw);
            TicketRow row = shatterImmune ? ForgeData.ZeroShatterTickets : ForgeData.GetBaseTickets(sw.Level);
            var p = ToProb(row);

            if (!shatterImmune)
            {
                // 黑色绳结: base destroy -60 -> maintain
                if (HasRelic("steady_anvil") && p.Destroy > 0)
                {
                    int cut = Math.Min(p.Destroy, 60);
                    p.Destroy -= cut;
                    p.Maintain += cut;
                }

                // 开裂的接合片: -15% relative destroy per damage stack (up to 4 stacks = -60%)
                if (HasRelic("cracked_joint") && sw.DamageStacks > 0 && p.Destroy > 0)
                {
                    double ratio = Math.Min(0.6, sw.DamageStacks * 0.15);
                    int cut = (int)Math.Round(p.Destroy * ratio);
                    p.Destroy -= cut;
                    p.Maintain += cut;
                }
            }

            // 败王玉玺 & 完美魔力核: bonus GreatSuccess tickets
            int bonusGreat = 0;
            if (HasRelic("pain_temper") && sw.PainBuff) bonusGreat += 120;
            if (HasRelic("swift_arm") && IsFrenzyActiveOn(sw)) bonusGreat += 100;

            if (bonusGreat > 0)
            {
                int rem = bonusGreat;
                int takeMaintain = Math.Min(p.Maintain, rem);
                p.Maintain -= takeMaintain;
                p.GreatSuccess += takeMaintain;
                rem -= takeMaintain;

                if (rem > 0)
                {
                    int takeDamage = Math.Min(p.Damage, rem);
                    p.Damage -= takeDamage;
                    p.GreatSuccess += takeDamage;
                    rem -= takeDamage;
                }
                if (rem > 0)
                {
                    int takeSuccess = Math.Min(p.Success, rem);
                    p.Success -= takeSuccess;
                    p.GreatSuccess += takeSuccess;
                    rem -= takeSuccess;
                }
            }

            int sum = p.Total;
            if (sum != 1000)
            {
                p.Maintain += (1000 - sum);
            }
            return p;
        }

        private static EffectiveProbabilities ToProb(TicketRow row)
        {
            return new EffectiveProbabilities
            {
                Destroy = row.Destroy,
                Damage = row.Damage,
                Maintain = row.Maintain,
                Success = row.Success,
                GreatSuccess = row.GreatSuccess
            };
        }

        // -------------------- Preheat & Strike & Frenzy --------------------

        public ActionResult PreheatSword()
        {
            var sw = GetSelectedSword();
            if (sw == null) return ActionResult.Fail("剑架为空");
            if (sw.Strikes > 0) return ActionResult.Fail("已锻打过的剑无法再预热");
            if (sw.Preheated) return ActionResult.Fail("该剑已完成预热");

            sw.Preheated = true;
            sw.PreheatLeft = GetPreheatStrikes();
            return ActionResult.Success("预热完成：前 " + sw.PreheatLeft + " 锤免碎");
        }

        public ActionResult UseCoolStardust()
        {
            var sw = GetSelectedSword();
            if (sw == null) return ActionResult.Fail("无选中剑");
            if (GetItemCount("cool_stardust") <= 0) return ActionResult.Fail("冷却的星屑不足");
            if (IsFrenzyActiveOn(sw)) return ActionResult.Fail("当前已在入神状态");

            int req = GetFrenzyRequiredPips();
            State.Items["cool_stardust"] = GetItemCount("cool_stardust") - 1;
            sw.FrenzyPips = Math.Min(req, sw.FrenzyPips + 5);
            return ActionResult.Success("星屑充能 +5");
        }

        private StrikeSnapshot CaptureStrikeSnapshot()
        {
            var snap = new StrikeSnapshot
            {
                SelectedSwordId = State.SelectedSwordId,
                Gold = State.Gold,
                ChaliceTributeToday = State.ChaliceTributeToday,
                GiantSpineCharge = State.GiantSpineCharge,
                GiantSpineShields = State.GiantSpineShields,
                WireSheathUsedToday = State.WireSheathUsedToday,
                TwinCountToday = State.TwinCountToday,
                PendingInheritLevel = State.PendingInheritLevel,
                Frenzy = State.Frenzy.Clone()
            };
            for (int i = 0; i < State.Swords.Count; i++)
            {
                snap.Swords.Add(State.Swords[i].Clone());
            }
            return snap;
        }

        public ActionResult UseRegretClock()
        {
            if (GetItemCount("regret_clock") <= 0)
            {
                return ActionResult.Fail("悔恨的发条不足");
            }
            if (State.PrevStrikeSnapshot == null)
            {
                return ActionResult.Fail("没有可回溯的上一锤记录");
            }

            var snap = State.PrevStrikeSnapshot;
            State.Items["regret_clock"] = GetItemCount("regret_clock") - 1;
            State.Swords.Clear();
            for (int i = 0; i < snap.Swords.Count; i++)
            {
                State.Swords.Add(snap.Swords[i].Clone());
            }
            State.SelectedSwordId = snap.SelectedSwordId;
            State.Gold = snap.Gold;
            State.ChaliceTributeToday = snap.ChaliceTributeToday;
            State.GiantSpineCharge = snap.GiantSpineCharge;
            State.GiantSpineShields = snap.GiantSpineShields;
            State.WireSheathUsedToday = snap.WireSheathUsedToday;
            State.TwinCountToday = snap.TwinCountToday;
            State.PendingInheritLevel = snap.PendingInheritLevel;
            State.Frenzy = snap.Frenzy.Clone();
            State.PendingShatter = null;
            State.PrevStrikeSnapshot = null;

            return ActionResult.Success("悔恨的发条生效：已回溯上一锤结果");
        }

        public StrikeResult StrikeSword(int? forcedRoll = null, bool skipRescuePrompt = false, double? forcedTwinRoll = null)
        {
            if (State.StarterRelicChoices.Count > 0 || State.PendingShatter != null || State.GameOver || State.Boss.Active)
            {
                return new StrikeResult { Ok = false, Reason = "当前有待处理事件" };
            }

            var sw = GetSelectedSword();
            if (sw == null)
            {
                return new StrikeResult { Ok = false, Reason = "剑架上没有剑" };
            }

            var snapshot = CaptureStrikeSnapshot();
            int reqPips = GetFrenzyRequiredPips();
            bool frenzyJustStarted = false;

            // 10-strike charge -> next strike triggers 4s Frenzy (0% shatter)
            if (!IsFrenzyActiveOn(sw) && sw.FrenzyPips >= reqPips)
            {
                float dur = GetFrenzyDuration();
                State.Frenzy = new FrenzyState
                {
                    Active = true,
                    SwordId = sw.Id,
                    TimeLeft = dur,
                    Duration = dur,
                    TookDamage = false,
                    StrikesInFrenzy = 0
                };
                sw.FrenzyPips = 0;
                frenzyJustStarted = true;
            }

            bool inFrenzy = IsFrenzyActiveOn(sw);
            var probs = GetEffectiveTickets(sw);
            int roll = forcedRoll.HasValue
                ? Math.Max(0, Math.Min(999, forcedRoll.Value))
                : _rng.NextInt(1000);

            sw.PainBuff = false;
            if (sw.PreheatLeft > 0) sw.PreheatLeft--;
            sw.Strikes++;
            State.Stats.TotalStrikes++;

            if (inFrenzy)
            {
                State.Frenzy.StrikesInFrenzy++;
            }
            else
            {
                sw.FrenzyPips = Math.Min(reqPips, sw.FrenzyPips + 1);
            }

            StrikeOutcome outcome;
            if (roll < probs.Destroy) outcome = StrikeOutcome.Destroy;
            else if (roll < probs.Destroy + probs.Damage) outcome = StrikeOutcome.Damage;
            else if (roll < probs.Destroy + probs.Damage + probs.Maintain) outcome = StrikeOutcome.Maintain;
            else if (roll < probs.Destroy + probs.Damage + probs.Maintain + probs.Success) outcome = StrikeOutcome.Success;
            else outcome = StrikeOutcome.GreatSuccess;

            State.PrevStrikeSnapshot = snapshot;
            string relicTriggered = null;

            // Auto shatter-shield relics
            if (outcome == StrikeOutcome.Destroy)
            {
                if (HasRelic("wire_sheath") && !State.WireSheathUsedToday)
                {
                    State.WireSheathUsedToday = true;
                    outcome = StrikeOutcome.Success;
                    relicTriggered = "铁丝缠鞘抵消破坏并+1级！";
                }
                else if (HasRelic("unyielding_stone") && !sw.UnyieldingUsed)
                {
                    sw.UnyieldingUsed = true;
                    outcome = StrikeOutcome.Maintain;
                    relicTriggered = "不倒基石护剑：破坏转为维持！";
                }
                else if (HasRelic("giant_spine") && State.GiantSpineShields > 0)
                {
                    State.GiantSpineShields--;
                    outcome = StrikeOutcome.Damage;
                    relicTriggered = "巨人脊骨护盾：破坏转为损伤！";
                }
            }

            var result = new StrikeResult
            {
                Ok = true,
                Outcome = outcome,
                Roll = roll,
                Probabilities = probs,
                FrenzyJustStarted = frenzyJustStarted,
                RelicTriggered = relicTriggered
            };

            if (outcome == StrikeOutcome.Destroy)
            {
                bool hasRescue = GetItemCount("dragon_scale") > 0 || GetItemCount("regret_clock") > 0;
                if (hasRescue && !skipRescuePrompt)
                {
                    State.PendingShatter = new PendingShatterState
                    {
                        SwordId = sw.Id,
                        Level = sw.Level,
                        PeakValue = sw.PeakValue
                    };
                    result.Outcome = StrikeOutcome.PendingShatter;
                    result.SwordLevel = sw.Level;
                    result.SwordValue = GetSwordValue(sw);
                    return result;
                }

                FinalizeShatter(sw, result);
                return result;
            }

            if (outcome == StrikeOutcome.Damage)
            {
                if (sw.Level > 0) sw.Level -= 1;
                sw.DamageStacks++;
                if (inFrenzy) State.Frenzy.TookDamage = true;

                if (HasRelic("pain_temper")) sw.PainBuff = true;
                if (HasRelic("split_crown"))
                {
                    State.Gold += (long)Math.Round(sw.BaseValue * 0.5);
                }
                if (HasRelic("giant_spine"))
                {
                    State.GiantSpineCharge++;
                    if (State.GiantSpineCharge >= 2)
                    {
                        State.GiantSpineCharge = 0;
                        State.GiantSpineShields = Math.Min(3, State.GiantSpineShields + 1);
                    }
                }
            }
            else if (outcome == StrikeOutcome.Success)
            {
                sw.Level += 1;
                long val = GetSwordValue(sw);
                sw.PeakValue = Math.Max(sw.PeakValue, val);
                if (sw.Level > State.Stats.MaxSwordLevel) State.Stats.MaxSwordLevel = sw.Level;
                if (val > State.Stats.MaxSwordValue) State.Stats.MaxSwordValue = val;
            }
            else if (outcome == StrikeOutcome.GreatSuccess)
            {
                double m = GetValueMultiplier();
                sw.Level += 2;
                // Great Success permanently multiplies sword value by 2.5x instead of m^2
                sw.GreatMult = (sw.GreatMult <= 0 ? 1.0 : sw.GreatMult) * (ForgeData.GreatSuccessMult / (m * m));
                State.Stats.TotalGreat++;
                long val = GetSwordValue(sw);
                sw.PeakValue = Math.Max(sw.PeakValue, val);
                if (sw.Level > State.Stats.MaxSwordLevel) State.Stats.MaxSwordLevel = sw.Level;
                if (val > State.Stats.MaxSwordValue) State.Stats.MaxSwordValue = val;
            }

            // Twin Seal (双生印): 6% chance to duplicate same-level sword (max 2/day)
            if (HasRelic("twin_seal") && State.TwinCountToday < 2)
            {
                double twinRoll = forcedTwinRoll ?? _rng.NextDouble();
                if (twinRoll < 0.06)
                {
                    State.TwinCountToday++;
                    var copy = SpawnNewSword(sw.Level, sw.BaseValue);
                    copy.GreatMult = sw.GreatMult;
                    copy.PeakValue = Math.Max(copy.PeakValue, GetSwordValue(copy));
                    result.Duplicated = true;
                }
            }

            result.SwordLevel = sw.Level;
            result.SwordValue = GetSwordValue(sw);
            return result;
        }

        public ActionResult RescueShatterWithDragonScale()
        {
            if (State.PendingShatter == null) return ActionResult.Fail("当前没有待挽回的碎剑");
            if (GetItemCount("dragon_scale") <= 0) return ActionResult.Fail("裂开的龙鳞不足");

            State.Items["dragon_scale"] = GetItemCount("dragon_scale") - 1;
            State.PendingShatter = null;
            return ActionResult.Success("裂开的龙鳞抵挡了碎剑！");
        }

        public ActionResult ConfirmPendingShatter()
        {
            if (State.PendingShatter == null) return ActionResult.Fail("当前没有待处理的碎剑");
            var sw = State.Swords.Find(s => s.Id == State.PendingShatter.SwordId);
            State.PendingShatter = null;
            if (sw != null)
            {
                FinalizeShatter(sw, new StrikeResult());
            }
            return ActionResult.Success("剑胚已碎裂");
        }

        private void FinalizeShatter(Sword sword, StrikeResult result)
        {
            State.Stats.TotalShatters++;
            State.Swords.Remove(sword);

            if (State.Frenzy.Active && State.Frenzy.SwordId == sword.Id)
            {
                State.Frenzy.Active = false;
                State.Frenzy.SwordId = 0;
                State.Frenzy.TimeLeft = 0f;
            }

            if (HasRelic("undertaker_chalice") && sword.PeakValue > 0)
            {
                long add = (long)Math.Round(sword.PeakValue * 0.3);
                State.ChaliceTributeToday += add;
                result.ChaliceTributeAdded = add;
            }

            if (HasRelic("broken_excalibur") && sword.Level > 0)
            {
                int inh = Math.Max(1, (int)Math.Floor(sword.Level * 0.4));
                State.PendingInheritLevel = Math.Max(State.PendingInheritLevel, inh);
                result.InheritedLevel = inh;
                ApplyPendingInheritToExistingUnhammered();
            }

            if (HasRelic("ash_tax") && sword.PeakValue > 0)
            {
                long g = (long)Math.Round(sword.PeakValue * 0.2);
                State.Gold += g;
                result.AshGoldAdded = g;
            }

            if (State.SelectedSwordId == sword.Id)
            {
                State.SelectedSwordId = State.Swords.Count > 0 ? State.Swords[0].Id : 0;
            }
        }

        public bool TickFrenzy(float dt)
        {
            if (dt <= 0f) return false;
            bool ended = false;

            if (State.Frenzy.Active)
            {
                State.Frenzy.TimeLeft -= dt;
                if (State.Frenzy.TimeLeft <= 0f)
                {
                    int swId = State.Frenzy.SwordId;
                    bool tookDamage = State.Frenzy.TookDamage;
                    State.Frenzy.Active = false;
                    State.Frenzy.TimeLeft = 0f;
                    State.Frenzy.SwordId = 0;
                    ended = true;

                    // 铃铛项圈: +1 level if Frenzy ends with 0 Damage taken
                    if (!tookDamage && HasRelic("star_hammer"))
                    {
                        var sw = State.Swords.Find(s => s.Id == swId);
                        if (sw != null)
                        {
                            sw.Level += 1;
                            long val = GetSwordValue(sw);
                            sw.PeakValue = Math.Max(sw.PeakValue, val);
                            if (sw.Level > State.Stats.MaxSwordLevel) State.Stats.MaxSwordLevel = sw.Level;
                            if (val > State.Stats.MaxSwordValue) State.Stats.MaxSwordValue = val;
                        }
                    }
                }
            }

            if (State.Boss.Active && !State.Boss.Victory && !State.Boss.Defeat)
            {
                TickBoss(dt);
            }

            return ended;
        }

        // -------------------- Relic Vending Machine (Sword-as-Currency) --------------------

        /// <summary>
        /// Inserts a physical sword into the Relic Vending Machine slot (+1 剑币).
        /// Vending machine strictly takes swords, NEVER gold!
        /// </summary>
        public ActionResult InsertSwordToVendingMachine(int? swordId = null)
        {
            var sw = swordId.HasValue
                ? State.Swords.Find(s => s.Id == swordId.Value)
                : GetSelectedSword();

            if (sw == null) return ActionResult.Fail("没有可投入售卖机的实体剑");

            State.Swords.Remove(sw);
            if (State.Frenzy.Active && State.Frenzy.SwordId == sw.Id)
            {
                State.Frenzy.Active = false;
                State.Frenzy.SwordId = 0;
            }
            if (State.SelectedSwordId == sw.Id)
            {
                State.SelectedSwordId = State.Swords.Count > 0 ? State.Swords[0].Id : 0;
            }

            State.VendingSwordCoins += 1;
            return ActionResult.Success("已投入 1 把剑，当前剑币：" + State.VendingSwordCoins);
        }

        public ActionResult BuyRelic(int slotIndex, string discardRelicId = null)
        {
            if (slotIndex < 0 || slotIndex >= State.ShopRelics.Count)
            {
                return ActionResult.Fail("无效的货架编号");
            }
            var slot = State.ShopRelics[slotIndex];
            if (slot.Bought) return ActionResult.Fail("该遗物已售罄");

            var relic = ForgeData.GetRelic(slot.RelicId);
            if (relic == null) return ActionResult.Fail("未知遗物");
            if (HasRelic(relic.Id)) return ActionResult.Fail("已拥有该遗物");

            if (State.VendingSwordCoins < relic.CostSwords)
            {
                return ActionResult.Fail($"剑币不足（需 {relic.CostSwords} 把剑，当前 {State.VendingSwordCoins} 剑币，售卖机不收金币）");
            }

            if (State.Relics.Count >= ForgeData.MaxRelicSlots)
            {
                if (string.IsNullOrEmpty(discardRelicId) || !HasRelic(discardRelicId))
                {
                    return ActionResult.Fail("遗物槽已满（8/8），需指定要替换的旧遗物");
                }
                State.Relics.Remove(discardRelicId);
            }

            State.VendingSwordCoins -= relic.CostSwords;
            State.Relics.Add(relic.Id);
            slot.Bought = true;
            return ActionResult.Success("获得遗物：" + relic.Name);
        }

        public ActionResult RerollRelics(bool freeFromAd = false)
        {
            if (freeFromAd)
            {
                if (State.AdRerollUsedToday) return ActionResult.Fail("今日免费刷新已用完");
                State.AdRerollUsedToday = true;
                RollRelicShop();
                return ActionResult.Success("激励广告免费刷新成功");
            }

            int cost = GetRerollCost();
            if (State.Gold < cost) return ActionResult.Fail($"金币不足（需 {cost} G）");
            State.Gold -= cost;
            State.RerollsToday++;
            RollRelicShop();
            return ActionResult.Success($"花费 {cost} G 刷新遗物售卖机");
        }

        // -------------------- Dragon Tribute Altar & Bell --------------------

        public ActionResult SubmitSwordToTribute(int? swordId = null, bool? setOnAltar = null)
        {
            var sw = swordId.HasValue
                ? State.Swords.Find(s => s.Id == swordId.Value)
                : GetSelectedSword();
            if (sw == null) return ActionResult.Fail("未找到要提交的剑");

            sw.OnAltar = setOnAltar ?? !sw.OnAltar;
            return ActionResult.Success(sw.OnAltar ? "已放上贡台" : "已从贡台取回");
        }

        public AltarSummary GetAltarSummary()
        {
            long altarSwordValue = 0;
            int altarCount = 0;
            for (int i = 0; i < State.Swords.Count; i++)
            {
                if (State.Swords[i].OnAltar)
                {
                    altarSwordValue += GetSwordValue(State.Swords[i]);
                    altarCount++;
                }
            }

            long chalice = State.ChaliceTributeToday;
            long totalTribute = altarSwordValue + chalice;
            long target = ForgeData.GetTributeTarget(State.Day);
            double goldMult = HasRelic("greed_scale") ? 1.4 : 1.0;
            long goldReward = (long)Math.Round(altarSwordValue * goldMult);
            long shortfall = Math.Max(0, target - totalTribute);
            bool willSave = shortfall > 0 &&
                            HasRelic("smith_will") &&
                            State.SmithWillLeft > 0 &&
                            (double)shortfall / target <= 0.15;

            return new AltarSummary
            {
                AltarCount = altarCount,
                AltarSwordValue = altarSwordValue,
                ChaliceTribute = chalice,
                TotalTribute = totalTribute,
                Target = target,
                GoldReward = goldReward,
                Met = totalTribute >= target,
                Shortfall = shortfall,
                WillSave = willSave
            };
        }

        public BellSettlementResult RingTributeBell()
        {
            if (State.PendingShatter != null || State.StarterRelicChoices.Count > 0 || State.GameOver || State.Boss.Active)
            {
                return new BellSettlementResult { Ok = false, Reason = "当前无法摇铃" };
            }

            var sum = GetAltarSummary();
            State.Frenzy.Active = false;
            State.Frenzy.SwordId = 0;

            // Consume altar swords and convert to Gold (Gold NEVER counts as tribute)
            State.Swords.RemoveAll(s => s.OnAltar);
            State.Gold += sum.GoldReward;
            if (!State.Swords.Exists(s => s.Id == State.SelectedSwordId))
            {
                State.SelectedSwordId = State.Swords.Count > 0 ? State.Swords[0].Id : 0;
            }

            bool passed = sum.Met;
            bool waivedByWill = false;
            if (!passed && sum.WillSave)
            {
                State.SmithWillLeft--;
                passed = true;
                waivedByWill = true;
            }

            if (passed)
            {
                State.Stats.TributesMet++;
                // Day 24 tribute met -> Dragon Boss Finale!
                if (State.Day == ForgeData.ContractDays && !State.DragonDefeated)
                {
                    StartDragonBoss();
                    return new BellSettlementResult
                    {
                        Ok = true,
                        Passed = true,
                        WaivedByWill = waivedByWill,
                        BossStarted = true,
                        GoldEarned = sum.GoldReward,
                        TotalTribute = sum.TotalTribute,
                        Target = sum.Target,
                        DragonRage = State.DragonRage,
                        NextDay = State.Day
                    };
                }

                AdvanceToNextDay();
                return new BellSettlementResult
                {
                    Ok = true,
                    Passed = true,
                    WaivedByWill = waivedByWill,
                    GoldEarned = sum.GoldReward,
                    TotalTribute = sum.TotalTribute,
                    Target = sum.Target,
                    DragonRage = State.DragonRage,
                    NextDay = State.Day,
                    GhostArrived = State.GhostMerchant.Active
                };
            }

            // Failed tribute -> +1 Dragon Rage (3 strikes = Game Over)
            State.DragonRage++;
            if (State.DragonRage >= ForgeData.MaxDragonRage)
            {
                State.GameOver = true;
                State.Phase = GamePhase.GameOver;
                return new BellSettlementResult
                {
                    Ok = true,
                    Passed = false,
                    GameOver = true,
                    GoldEarned = sum.GoldReward,
                    TotalTribute = sum.TotalTribute,
                    Target = sum.Target,
                    DragonRage = State.DragonRage,
                    NextDay = State.Day
                };
            }

            AdvanceToNextDay();
            return new BellSettlementResult
            {
                Ok = true,
                Passed = false,
                GameOver = false,
                GoldEarned = sum.GoldReward,
                TotalTribute = sum.TotalTribute,
                Target = sum.Target,
                DragonRage = State.DragonRage,
                NextDay = State.Day,
                GhostArrived = State.GhostMerchant.Active
            };
        }

        public ActionResult ForgiveOneDragonRageViaAd()
        {
            if (State.AdRageForgiveUsedInRun) return ActionResult.Fail("本局已使用过巨龙息怒机会");
            if (State.DragonRage <= 0) return ActionResult.Fail("当前没有巨龙怒气");

            State.AdRageForgiveUsedInRun = true;
            State.DragonRage = Math.Max(0, State.DragonRage - 1);
            if (State.GameOver && State.DragonRage < ForgeData.MaxDragonRage)
            {
                State.GameOver = false;
                State.Phase = State.EndlessMode ? GamePhase.Endless : GamePhase.Workshop;
                AdvanceToNextDay();
            }
            return ActionResult.Success("巨龙怒气 -1");
        }

        private void AdvanceToNextDay()
        {
            State.Day += 1;
            State.ChaliceTributeToday = 0;
            State.WireSheathUsedToday = false;
            State.TwinCountToday = 0;
            State.RerollsToday = 0;
            State.AdRerollUsedToday = false;
            State.AdRescueUsedToday = false;
            State.PrevStrikeSnapshot = null;

            DeliverMorningSwords(ForgeData.DailyMorningSwords);
            RollRelicShop();

            // Ghost Merchant visits every 3 days (Day 3, 6, 9, ...)
            if (State.Day % 3 == 0)
            {
                State.GhostMerchant.Active = true;
                State.GhostMerchant.Stock.Clear();
                for (int i = 0; i < ForgeData.GhostItems.Length; i++)
                {
                    var item = ForgeData.GhostItems[i];
                    State.GhostMerchant.Stock[item.Id] = item.BaseStock;
                }
            }
            else
            {
                State.GhostMerchant.Active = false;
                State.GhostMerchant.Stock.Clear();
            }

            State.Phase = State.EndlessMode ? GamePhase.Endless : GamePhase.Workshop;
        }

        // -------------------- Ghost Merchant --------------------

        public ActionResult BuyGhostItem(int index)
        {
            if (index < 0 || index >= ForgeData.GhostItems.Length)
            {
                return ActionResult.Fail("无效的幽灵商人商品索引");
            }
            return BuyGhostItemById(ForgeData.GhostItems[index].Id);
        }

        public ActionResult BuyGhostItemById(string itemId)
        {
            if (!State.GhostMerchant.Active) return ActionResult.Fail("幽灵商人今日未到访");
            var item = ForgeData.GetGhostItem(itemId);
            if (item == null) return ActionResult.Fail("未知商品");

            int left = State.GhostMerchant.Stock.TryGetValue(itemId, out int s) ? s : 0;
            if (left <= 0) return ActionResult.Fail("已售罄");

            long price = ForgeData.GetGhostItemPrice(item, State.Day);
            if (State.Gold < price) return ActionResult.Fail($"金币不足（需 {price} G）");

            State.Gold -= price;
            State.GhostMerchant.Stock[itemId] = left - 1;

            if (itemId == "iron_blank")
            {
                SpawnNewSword(0);
            }
            else if (itemId == "refined_blank")
            {
                SpawnNewSword(3);
            }
            else
            {
                State.Items[itemId] = GetItemCount(itemId) + 1;
            }

            return ActionResult.Success($"购买 {item.Name} 成功（-{price} G）");
        }

        // -------------------- Day 24 Dragon Boss & Endless Mode --------------------

        public void StartDragonBoss()
        {
            if (State.Swords.Count == 0)
            {
                SpawnNewSword(5);
            }

            Sword best = State.Swords[0];
            for (int i = 1; i < State.Swords.Count; i++)
            {
                if (GetSwordValue(State.Swords[i]) > GetSwordValue(best))
                {
                    best = State.Swords[i];
                }
            }

            State.Boss = new DragonBossState
            {
                Active = true,
                Victory = false,
                Defeat = false,
                Hp = ForgeData.DragonBossMaxHp,
                MaxHp = ForgeData.DragonBossMaxHp,
                PlayerHp = ForgeData.PlayerBossMaxHp,
                PlayerMaxHp = ForgeData.PlayerBossMaxHp,
                Shield = HasRelic("undertaker_chalice") ? 150 : 0,
                DragonAtkTimer = 2.8f,
                TimeLeft = 120f,
                SwordId = best.Id,
                UltCooldown = 0f,
                Slashes = 0,
                TotalDamage = 0
            };
            State.Phase = GamePhase.DragonBoss;
        }

        public Sword GetBossSword()
        {
            var found = State.Swords.Find(s => s.Id == State.Boss.SwordId);
            return found ?? (State.Swords.Count > 0 ? State.Swords[0] : null);
        }

        public BossAttackResult AttackDragonBoss(bool useUltimate = false)
        {
            var b = State.Boss;
            if (!b.Active || b.Victory || b.Defeat)
            {
                return new BossAttackResult { Ok = false, Reason = "当前不在巨龙战中" };
            }

            var sw = GetBossSword();
            if (sw == null) return new BossAttackResult { Ok = false, Reason = "没有可用的剑" };

            int atk = ForgeData.GetBossAttackPower(GetSwordValue(sw));
            int dmg;
            if (useUltimate)
            {
                if (sw.Level < 30) return new BossAttackResult { Ok = false, Reason = "需 +30 弑龙终极剑解锁终极形态技能" };
                if (b.UltCooldown > 0f) return new BossAttackResult { Ok = false, Reason = "终极技能冷却中" };
                dmg = atk * 3;
                b.UltCooldown = 3.5f;
            }
            else
            {
                dmg = atk;
            }

            b.Hp = Math.Max(0, b.Hp - dmg);
            b.Slashes++;
            b.TotalDamage += dmg;

            if (b.Hp <= 0)
            {
                b.Active = false;
                b.Victory = true;
                State.DragonDefeated = true;
                State.Phase = GamePhase.Victory;
                return new BossAttackResult
                {
                    Ok = true,
                    Damage = dmg,
                    BossHpLeft = 0,
                    Victory = true,
                    UsedUltimate = useUltimate
                };
            }

            return new BossAttackResult
            {
                Ok = true,
                Damage = dmg,
                BossHpLeft = b.Hp,
                Victory = false,
                UsedUltimate = useUltimate
            };
        }

        private void TickBoss(float dt)
        {
            var b = State.Boss;
            if (b.UltCooldown > 0f) b.UltCooldown = Math.Max(0f, b.UltCooldown - dt);

            b.TimeLeft -= dt;
            if (b.TimeLeft <= 0f)
            {
                b.Active = false;
                b.Defeat = true;
                State.GameOver = true;
                State.Phase = GamePhase.GameOver;
                return;
            }

            b.DragonAtkTimer -= dt;
            if (b.DragonAtkTimer <= 0f)
            {
                b.DragonAtkTimer = 2.8f;
                int dragonDmg = 85;
                if (b.Shield > 0)
                {
                    int absorbed = Math.Min(b.Shield, dragonDmg);
                    b.Shield -= absorbed;
                    dragonDmg -= absorbed;
                }
                b.PlayerHp = Math.Max(0, b.PlayerHp - dragonDmg);
                if (b.PlayerHp <= 0)
                {
                    b.Active = false;
                    b.Defeat = true;
                    State.GameOver = true;
                    State.Phase = GamePhase.GameOver;
                }
            }
        }

        public ActionResult StartEndlessMode()
        {
            if (!State.DragonDefeated) return ActionResult.Fail("尚未击败第24天巨龙");
            State.Boss.Victory = false;
            State.EndlessMode = true;
            State.Phase = GamePhase.Endless;
            AdvanceToNextDay();
            return ActionResult.Success("已开启无尽模式（第25天起）");
        }

        // -------------------- Zero-Reflection JSON Save/Load (IL2CPP WebGL Safe) --------------------

        public string SaveToJson()
        {
            var sb = new StringBuilder(2048);
            var ic = CultureInfo.InvariantCulture;
            sb.Append('{');
            sb.Append("\"day\":").Append(State.Day);
            sb.Append(",\"phase\":").Append((int)State.Phase);
            sb.Append(",\"gold\":").Append(State.Gold);
            sb.Append(",\"dragonRage\":").Append(State.DragonRage);
            sb.Append(",\"nextSwordId\":").Append(State.NextSwordId);
            sb.Append(",\"selectedSwordId\":").Append(State.SelectedSwordId);
            sb.Append(",\"vendingSwordCoins\":").Append(State.VendingSwordCoins);
            sb.Append(",\"rerollsToday\":").Append(State.RerollsToday);
            sb.Append(",\"chaliceTributeToday\":").Append(State.ChaliceTributeToday);
            sb.Append(",\"giantSpineCharge\":").Append(State.GiantSpineCharge);
            sb.Append(",\"giantSpineShields\":").Append(State.GiantSpineShields);
            sb.Append(",\"wireSheathUsedToday\":").Append(State.WireSheathUsedToday ? "true" : "false");
            sb.Append(",\"twinCountToday\":").Append(State.TwinCountToday);
            sb.Append(",\"smithWillLeft\":").Append(State.SmithWillLeft);
            sb.Append(",\"pendingInheritLevel\":").Append(State.PendingInheritLevel);
            sb.Append(",\"dragonDefeated\":").Append(State.DragonDefeated ? "true" : "false");
            sb.Append(",\"endlessMode\":").Append(State.EndlessMode ? "true" : "false");
            sb.Append(",\"gameOver\":").Append(State.GameOver ? "true" : "false");
            sb.Append(",\"adRageForgiveUsedInRun\":").Append(State.AdRageForgiveUsedInRun ? "true" : "false");

            sb.Append(",\"relics\":[");
            for (int i = 0; i < State.Relics.Count; i++)
            {
                if (i > 0) sb.Append(',');
                AppendJsonString(sb, State.Relics[i]);
            }
            sb.Append(']');

            sb.Append(",\"starterRelics\":[");
            for (int i = 0; i < State.StarterRelicChoices.Count; i++)
            {
                if (i > 0) sb.Append(',');
                AppendJsonString(sb, State.StarterRelicChoices[i]);
            }
            sb.Append(']');

            sb.Append(",\"shopRelics\":[");
            for (int i = 0; i < State.ShopRelics.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"id\":");
                AppendJsonString(sb, State.ShopRelics[i].RelicId);
                sb.Append(",\"bought\":").Append(State.ShopRelics[i].Bought ? "true" : "false").Append('}');
            }
            sb.Append(']');

            sb.Append(",\"swords\":[");
            for (int i = 0; i < State.Swords.Count; i++)
            {
                if (i > 0) sb.Append(',');
                var s = State.Swords[i];
                sb.Append('{');
                sb.Append("\"id\":").Append(s.Id);
                sb.Append(",\"level\":").Append(s.Level);
                sb.Append(",\"baseValue\":").Append(s.BaseValue);
                sb.Append(",\"greatMult\":").Append(s.GreatMult.ToString("R", ic));
                sb.Append(",\"strikes\":").Append(s.Strikes);
                sb.Append(",\"preheated\":").Append(s.Preheated ? "true" : "false");
                sb.Append(",\"preheatLeft\":").Append(s.PreheatLeft);
                sb.Append(",\"frenzyPips\":").Append(s.FrenzyPips);
                sb.Append(",\"damageStacks\":").Append(s.DamageStacks);
                sb.Append(",\"painBuff\":").Append(s.PainBuff ? "true" : "false");
                sb.Append(",\"unyieldingUsed\":").Append(s.UnyieldingUsed ? "true" : "false");
                sb.Append(",\"peakValue\":").Append(s.PeakValue);
                sb.Append(",\"onAltar\":").Append(s.OnAltar ? "true" : "false");
                sb.Append(",\"inherited\":").Append(s.Inherited ? "true" : "false");
                sb.Append('}');
            }
            sb.Append(']');

            sb.Append(",\"items\":{");
            bool firstItem = true;
            foreach (var kv in State.Items)
            {
                if (!firstItem) sb.Append(',');
                firstItem = false;
                AppendJsonString(sb, kv.Key);
                sb.Append(':').Append(kv.Value);
            }
            sb.Append('}');

            sb.Append(",\"ghostActive\":").Append(State.GhostMerchant.Active ? "true" : "false");
            sb.Append(",\"ghostStock\":{");
            bool firstGhost = true;
            foreach (var kv in State.GhostMerchant.Stock)
            {
                if (!firstGhost) sb.Append(',');
                firstGhost = false;
                AppendJsonString(sb, kv.Key);
                sb.Append(':').Append(kv.Value);
            }
            sb.Append('}');

            sb.Append('}');
            return sb.ToString();
        }

        public bool LoadFromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                var root = MiniJson.Parse(json) as Dictionary<string, object>;
                if (root == null) return false;

                var s = new RunState
                {
                    Day = GetInt(root, "day", 1),
                    Phase = (GamePhase)GetInt(root, "phase", 0),
                    Gold = GetLong(root, "gold", 0),
                    DragonRage = GetInt(root, "dragonRage", 0),
                    NextSwordId = GetInt(root, "nextSwordId", 1),
                    SelectedSwordId = GetInt(root, "selectedSwordId", 0),
                    VendingSwordCoins = GetInt(root, "vendingSwordCoins", 0),
                    RerollsToday = GetInt(root, "rerollsToday", 0),
                    ChaliceTributeToday = GetLong(root, "chaliceTributeToday", 0),
                    GiantSpineCharge = GetInt(root, "giantSpineCharge", 0),
                    GiantSpineShields = GetInt(root, "giantSpineShields", 0),
                    WireSheathUsedToday = GetBool(root, "wireSheathUsedToday", false),
                    TwinCountToday = GetInt(root, "twinCountToday", 0),
                    SmithWillLeft = GetInt(root, "smithWillLeft", 2),
                    PendingInheritLevel = GetInt(root, "pendingInheritLevel", 0),
                    DragonDefeated = GetBool(root, "dragonDefeated", false),
                    EndlessMode = GetBool(root, "endlessMode", false),
                    GameOver = GetBool(root, "gameOver", false),
                    AdRageForgiveUsedInRun = GetBool(root, "adRageForgiveUsedInRun", false)
                };

                if (root.TryGetValue("relics", out var rObj) && rObj is List<object> rList)
                {
                    foreach (var o in rList) if (o is string id) s.Relics.Add(id);
                }
                if (root.TryGetValue("starterRelics", out var stObj) && stObj is List<object> stList)
                {
                    foreach (var o in stList) if (o is string id) s.StarterRelicChoices.Add(id);
                }
                if (root.TryGetValue("shopRelics", out var shObj) && shObj is List<object> shList)
                {
                    foreach (var o in shList)
                    {
                        if (o is Dictionary<string, object> d)
                        {
                            s.ShopRelics.Add(new ShopRelicSlot
                            {
                                RelicId = d.TryGetValue("id", out var idObj) ? idObj as string : "",
                                Bought = GetBool(d, "bought", false)
                            });
                        }
                    }
                }
                if (root.TryGetValue("swords", out var swObj) && swObj is List<object> swList)
                {
                    foreach (var o in swList)
                    {
                        if (o is Dictionary<string, object> d)
                        {
                            s.Swords.Add(new Sword
                            {
                                Id = GetInt(d, "id", 1),
                                Level = GetInt(d, "level", 0),
                                BaseValue = GetInt(d, "baseValue", ForgeData.BaseSwordValue),
                                GreatMult = GetDouble(d, "greatMult", 1.0),
                                Strikes = GetInt(d, "strikes", 0),
                                Preheated = GetBool(d, "preheated", false),
                                PreheatLeft = GetInt(d, "preheatLeft", 0),
                                FrenzyPips = GetInt(d, "frenzyPips", 0),
                                DamageStacks = GetInt(d, "damageStacks", 0),
                                PainBuff = GetBool(d, "painBuff", false),
                                UnyieldingUsed = GetBool(d, "unyieldingUsed", false),
                                PeakValue = GetLong(d, "peakValue", ForgeData.BaseSwordValue),
                                OnAltar = GetBool(d, "onAltar", false),
                                Inherited = GetBool(d, "inherited", false)
                            });
                        }
                    }
                }
                if (root.TryGetValue("items", out var itObj) && itObj is Dictionary<string, object> itDict)
                {
                    foreach (var kv in itDict) s.Items[kv.Key] = Convert.ToInt32(kv.Value, CultureInfo.InvariantCulture);
                }

                s.GhostMerchant.Active = GetBool(root, "ghostActive", false);
                if (root.TryGetValue("ghostStock", out var gsObj) && gsObj is Dictionary<string, object> gsDict)
                {
                    foreach (var kv in gsDict) s.GhostMerchant.Stock[kv.Key] = Convert.ToInt32(kv.Value, CultureInfo.InvariantCulture);
                }

                State = s;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void AppendJsonString(StringBuilder sb, string s)
        {
            sb.Append('"');
            if (!string.IsNullOrEmpty(s))
            {
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                    else if (c == '\n') sb.Append("\\n");
                    else if (c == '\r') sb.Append("\\r");
                    else if (c == '\t') sb.Append("\\t");
                    else sb.Append(c);
                }
            }
            sb.Append('"');
        }

        private static int GetInt(Dictionary<string, object> d, string k, int fallback) =>
            d.TryGetValue(k, out var v) && v != null ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : fallback;

        private static long GetLong(Dictionary<string, object> d, string k, long fallback) =>
            d.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v, CultureInfo.InvariantCulture) : fallback;

        private static double GetDouble(Dictionary<string, object> d, string k, double fallback) =>
            d.TryGetValue(k, out var v) && v != null ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : fallback;

        private static bool GetBool(Dictionary<string, object> d, string k, bool fallback) =>
            d.TryGetValue(k, out var v) && v is bool b ? b : fallback;

        private static class MiniJson
        {
            public static object Parse(string json)
            {
                int idx = 0;
                return ParseValue(json, ref idx);
            }

            private static void SkipWs(string s, ref int i)
            {
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            }

            private static object ParseValue(string s, ref int i)
            {
                SkipWs(s, ref i);
                if (i >= s.Length) return null;
                char c = s[i];
                if (c == '{') return ParseObject(s, ref i);
                if (c == '[') return ParseArray(s, ref i);
                if (c == '"') return ParseString(s, ref i);
                if (c == 't') { i += 4; return true; }
                if (c == 'f') { i += 5; return false; }
                if (c == 'n') { i += 4; return null; }
                return ParseNumber(s, ref i);
            }

            private static Dictionary<string, object> ParseObject(string s, ref int i)
            {
                var dict = new Dictionary<string, object>();
                i++;
                while (true)
                {
                    SkipWs(s, ref i);
                    if (i >= s.Length || s[i] == '}') { i++; break; }
                    string key = ParseString(s, ref i);
                    SkipWs(s, ref i);
                    if (i < s.Length && s[i] == ':') i++;
                    dict[key] = ParseValue(s, ref i);
                    SkipWs(s, ref i);
                    if (i < s.Length && s[i] == ',') i++;
                }
                return dict;
            }

            private static List<object> ParseArray(string s, ref int i)
            {
                var list = new List<object>();
                i++;
                while (true)
                {
                    SkipWs(s, ref i);
                    if (i >= s.Length || s[i] == ']') { i++; break; }
                    list.Add(ParseValue(s, ref i));
                    SkipWs(s, ref i);
                    if (i < s.Length && s[i] == ',') i++;
                }
                return list;
            }

            private static string ParseString(string s, ref int i)
            {
                var sb = new StringBuilder();
                i++;
                while (i < s.Length)
                {
                    char c = s[i++];
                    if (c == '"') break;
                    if (c == '\\' && i < s.Length)
                    {
                        char n = s[i++];
                        if (n == 'n') sb.Append('\n');
                        else if (n == 'r') sb.Append('\r');
                        else if (n == 't') sb.Append('\t');
                        else sb.Append(n);
                    }
                    else sb.Append(c);
                }
                return sb.ToString();
            }

            private static object ParseNumber(string s, ref int i)
            {
                int start = i;
                while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E'))
                {
                    i++;
                }
                string raw = s.Substring(start, i - start);
                if (raw.IndexOf('.') >= 0 || raw.IndexOf('e') >= 0 || raw.IndexOf('E') >= 0)
                {
                    return double.Parse(raw, CultureInfo.InvariantCulture);
                }
                return long.Parse(raw, CultureInfo.InvariantCulture);
            }
        }
    }
}
