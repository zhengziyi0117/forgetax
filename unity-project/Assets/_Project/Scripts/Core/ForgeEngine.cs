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
        private readonly HashSet<string> _metaUnlockedRelics = new HashSet<string>();
        public RunState State { get; private set; }
        /// <summary>Number of players in a co-op workshop (1 = single-player default).</summary>
        public int CoopPlayerCount { get; set; } = 1;
        public string LocalBlacksmithName { get; set; } = "";

        public double GetCoopTributeMultiplier()
        {
            if (CoopPlayerCount <= 1) return 1.0;
            if (CoopPlayerCount == 2) return 1.35;
            if (CoopPlayerCount == 3) return 1.65;
            return 1.95;
        }

        public long GetEffectiveTributeTarget(int day)
        {
            return (long)Math.Round(ForgeData.GetTributeTarget(day) * GetCoopTributeMultiplier());
        }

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
                CalendarStartDate = DateTime.Now.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Phase = GamePhase.Workshop,
                Gold = 0,
                DragonRage = 0,
                NextSwordId = 1,
                SelectedSwordId = 0,
                VendingSwordCoins = 0,
                RerollsToday = 0,
                SmithWillLeft = 2
            };

            // Meta unlocks persist across runs / save slots.
            foreach (var id in _metaUnlockedRelics)
            {
                State.UnlockedRelics.Add(id);
            }

            State.Items["dragon_scale"] = 0;
            State.Items["regret_clock"] = 0;
            State.Items["cool_stardust"] = 0;

            DeliverMorningSwords(ForgeData.DailyMorningSwords);
            RollStarterRelics();
            RollRelicShop();
            State.WornVoucherRerollsLeft = 0;
            State.CollectorsHookUsedToday = 0;
        }

        // -------------------- Queries & Relic Helpers --------------------

        public bool HasRelic(string id)
        {
            return State.Relics.Contains(id);
        }

        public bool HasFusedDawnSword()
        {
            return HasRelic("dawn_restored_holy_sword") || (HasRelic("broken_holy_sword") && HasRelic("dawn_scabbard"));
        }
        private void MaybeFuseDawnSword()
        {
            if (HasRelic("dawn_restored_holy_sword")) return;
            if (HasRelic("broken_holy_sword") && HasRelic("dawn_scabbard"))
            {
                State.Relics.Remove("broken_holy_sword");
                State.Relics.Remove("dawn_scabbard");
                State.Relics.Add("dawn_restored_holy_sword");
            }
        }

        public int GetFrenzyRequiredPips()
        {
            return ForgeData.BaseFrenzyPips;
        }

        public float GetFrenzyDuration()
        {
            float d = ForgeData.BaseFrenzyDuration;
            if (HasRelic("undying_wick")) d += 2f;
            return d;
        }
        public float GetForgeSpeedMult(Sword sw = null)
        {
            float m = 1f;
            if (HasRelic("worn_grip")) m *= 1.15f;
            if (sw != null && IsFrenzyActiveOn(sw) && HasRelic("possessed_bellows")) m *= 1.25f;
            // 多巴胺注射器: +5% speed per uninterrupted strike, only outside Frenzy
            if (sw != null && !IsFrenzyActiveOn(sw) && HasRelic("dopamine_syringe")) m *= (1f + Math.Min(0.50f, sw.DopamineStacks * 0.05f));
            return m;
        }

        public int GetPreheatStrikes()
        {
            return ForgeData.BasePreheatStrikes;
        }

        public double GetValueMultiplier()
        {
            return ForgeData.BaseValueMult;
        }

        public long GetSwordValue(Sword sword)
        {
            if (sword == null) return 0;
            double mult = GetValueMultiplier();
            double gMult = sword.GreatMult <= 0 ? 1.0 : sword.GreatMult;
            double vMult = sword.ValueMult <= 0 ? 1.0 : sword.ValueMult;
            double baseVal = sword.BaseValue * Math.Pow(mult, sword.Level) + sword.FlatBonusValue;
            double v = baseVal * gMult * vMult;
            if (HasRelic("iron_signet")) v *= 1.25;
            if (HasRelic("dragon_signet") && sword.Level >= 12) v *= 1.5;
            return Math.Max(1L, (long)Math.Round(v, MidpointRounding.AwayFromZero));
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

        /// <summary>
        /// 流浪幽灵的账簿: number of Ghost Merchant display slots for the current visit.
        /// 4 by default, 6 from the visit after the ledger is owned (set when the merchant arrives).
        /// The UI must show at most this many offers. Returns 4 when the merchant is not visiting.
        /// </summary>
        public int GetGhostMerchantDisplaySlots()
        {
            int slots = State.GhostMerchant.DisplaySlots;
            if (slots <= 0) slots = 4;
            // Independent credit-stand slot (day 18+, until bought) sits on top of the normal slots.
            if (State.GhostMerchant.Offers != null && State.GhostMerchant.Offers.Contains("credit_stand")) slots += 1;
            return slots;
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

        public Sword SpawnNewSword(int level = 0, int? baseValueOverride = null,
            SwordSource? source = null, DeliveryLane? lane = null, int? familyBranch = null, SwordFamily? family = null)
        {
            SwordSource src = source ?? SwordSource.Delivered;
            int baseVal = baseValueOverride ?? SwordForms.BaseValueForSource(src);
            int lv = Math.Max(0, level);
            int inheritPips = 0;
            bool inherited = false;
            bool hungryBuff = false;
            int dawnBreakLevels = 0;

            if (lv == 0 && (State.PendingInheritLevel > 0 || State.PendingInheritPips > 0))
            {
                lv = State.PendingInheritLevel;
                inheritPips = Math.Min(GetFrenzyRequiredPips(), State.PendingInheritPips);
                State.PendingInheritLevel = 0;
                State.PendingInheritPips = 0;
                inherited = true;
                if (State.PendingDawnBreakLevels > 0)
                {
                    // 重获黎明的圣剑: inheriting sword keeps the broken sword's level for its -1.5%/level break reduction
                    dawnBreakLevels = State.PendingDawnBreakLevels;
                    State.PendingDawnBreakLevels = 0;
                }
            }
            if (lv == 0 && State.PendingHungryMolar)
            {
                hungryBuff = true;
                State.PendingHungryMolar = false;
            }

            DeliveryLane ln = lane ?? DeliveryLane.CitadelHoly;
            int branch = familyBranch ?? _rng.NextInt(2);
            SwordFamily fam;
            if (family.HasValue)
            {
                fam = family.Value;
            }
            else if (src == SwordSource.Merchant)
            {
                int roll = _rng.NextInt(3);
                fam = roll == 0 ? SwordFamily.WorldTree : (roll == 1 ? SwordFamily.Fishblade : SwordFamily.Funerary);
                ln = DeliveryLane.None;
            }
            else
            {
                fam = SwordFamily.Basic;
            }

            var sword = new Sword
            {
                Id = State.NextSwordId++,
                Level = lv,
                PeakLevel = lv,
                BaseValue = baseVal,
                FlatBonusValue = 0,
                GreatMult = 1.0,
                FrenzyPips = inheritPips,
                HungryMolarBuff = hungryBuff,
                Inherited = inherited,
                DawnInheritBreakLevels = dawnBreakLevels,
                Source = src,
                Lane = ln,
                FamilyBranch = branch & 1,
                Family = fam,
                ValueMult = 1.0
            };
            LockFamilyIfReady(sword);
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

        /// <summary>At +15+, lock the permanent family from lane + branch (delivered) or keep merchant family.</summary>
        private void LockFamilyIfReady(Sword sword)
        {
            if (sword == null) return;
            sword.NotePeakLevel();
            if (sword.Source == SwordSource.Merchant)
            {
                if (sword.Family < SwordFamily.WorldTree) sword.Family = SwordFamily.WorldTree;
                CheckSwordMasteryUnlock(sword);
                return;
            }
            if (sword.PeakLevel >= 15)
            {
                if (sword.Lane == DeliveryLane.CitadelHoly)
                    sword.Family = sword.FamilyBranch == 0 ? SwordFamily.Citadel : SwordFamily.Holy;
                else if (sword.Lane == DeliveryLane.SawDragon)
                    sword.Family = sword.FamilyBranch == 0 ? SwordFamily.Sawblade : SwordFamily.Dragonfang;
                else
                    sword.Family = sword.FamilyBranch == 0 ? SwordFamily.Runeblade : SwordFamily.Splitblade;
            }
            else if (sword.PeakLevel >= 9)
            {
                if (sword.Lane == DeliveryLane.CitadelHoly) sword.Family = SwordFamily.LaneCitadelHoly;
                else if (sword.Lane == DeliveryLane.SawDragon) sword.Family = SwordFamily.LaneSawDragon;
                else sword.Family = SwordFamily.LaneRuneSplit;
            }
            else
            {
                sword.Family = SwordFamily.Basic;
            }
            CheckSwordMasteryUnlock(sword);
        }

        private void CheckSwordMasteryUnlock(Sword sword)
        {
            if (sword == null || Math.Max(sword.Level, sword.PeakLevel) < 30) return;
            switch (sword.Family)
            {
                case SwordFamily.Citadel: UnlockMetaRelic("unyielding_cornerstone"); break;
                case SwordFamily.Holy: UnlockMetaRelic("dawn_scabbard"); break;
                case SwordFamily.Sawblade: UnlockMetaRelic("ceaseless_driveshaft"); break;
                case SwordFamily.Dragonfang: UnlockMetaRelic("dragon_heart"); break;
                case SwordFamily.Runeblade: UnlockMetaRelic("perfect_mana_core"); break;
                case SwordFamily.Splitblade: UnlockMetaRelic("seal_of_twins"); break;
                case SwordFamily.WorldTree: UnlockMetaRelic("eternal_seed"); break;
                case SwordFamily.Fishblade: UnlockMetaRelic("abyssal_pearl"); break;
                case SwordFamily.Funerary: UnlockMetaRelic("undertakers_ledger"); break;
            }
        }

        private void DeliverMorningSwords(int count, SwordSource source = SwordSource.Delivered)
        {
            // Verified: each delivery of three always has one sword per lane (shuffled).
            var lanes = new DeliveryLane[] { DeliveryLane.CitadelHoly, DeliveryLane.SawDragon, DeliveryLane.RuneSplit };
            for (int i = lanes.Length - 1; i > 0; i--)
            {
                int j = _rng.NextInt(i + 1);
                var tmp = lanes[i];
                lanes[i] = lanes[j];
                lanes[j] = tmp;
            }
            for (int i = 0; i < count; i++)
            {
                DeliveryLane lane = lanes[i % lanes.Length];
                SpawnNewSword(0, null, source, lane, _rng.NextInt(2), SwordFamily.Basic);
            }
        }

        private bool ApplyPendingInheritToExistingUnhammered()
        {
            if (State.PendingInheritLevel <= 0 && State.PendingInheritPips <= 0 && !State.PendingHungryMolar)
            {
                return false;
            }
            for (int i = 0; i < State.Swords.Count; i++)
            {
                var sw = State.Swords[i];
                if (sw.Strikes == 0 && !sw.OnAltar && !sw.Inherited)
                {
                    bool applied = false;
                    if (State.PendingInheritLevel > 0 || State.PendingInheritPips > 0)
                    {
                        sw.Level = Math.Max(sw.Level, State.PendingInheritLevel);
                        LockFamilyIfReady(sw);
                        sw.FrenzyPips = Math.Min(GetFrenzyRequiredPips(), sw.FrenzyPips + State.PendingInheritPips);
                        sw.Inherited = true;
                        State.PendingInheritLevel = 0;
                        State.PendingInheritPips = 0;
                        if (State.PendingDawnBreakLevels > 0)
                        {
                            sw.DawnInheritBreakLevels = State.PendingDawnBreakLevels;
                            State.PendingDawnBreakLevels = 0;
                        }
                        sw.PeakValue = Math.Max(sw.PeakValue, GetSwordValue(sw));
                        LockFamilyIfReady(sw);
                        applied = true;
                    }
                    if (sw.Level == 0 && State.PendingHungryMolar && !sw.HungryMolarBuff)
                    {
                        sw.HungryMolarBuff = true;
                        State.PendingHungryMolar = false;
                        applied = true;
                    }
                    if (applied) return true;
                }
            }
            return false;
        }

        // -------------------- Starter & Shop Relics --------------------

        private bool IsMetaRelicUnlocked(RelicDef r)
        {
            if (r == null || !r.RequiresMetaUnlock) return true;
            if (_metaUnlockedRelics.Contains(r.Id)) return true;
            for (int i = 0; i < State.UnlockedRelics.Count; i++)
            {
                if (State.UnlockedRelics[i] == r.Id) return true;
            }
            return false;
        }

        /// <summary>Unlock a masterwork / achievement relic for the shop pool. Persists across runs & save slots.</summary>
        public void UnlockMetaRelic(string relicId)
        {
            if (string.IsNullOrEmpty(relicId)) return;
            _metaUnlockedRelics.Add(relicId);
            if (!State.UnlockedRelics.Contains(relicId))
            {
                State.UnlockedRelics.Add(relicId);
            }
        }

        public bool IsMetaRelicUnlocked(string relicId)
        {
            return !string.IsNullOrEmpty(relicId) && (_metaUnlockedRelics.Contains(relicId) || State.UnlockedRelics.Contains(relicId));
        }

        public string SaveMetaUnlocksToJson()
        {
            var sb = new StringBuilder(128);
            sb.Append("{\"unlockedRelics\":[");
            bool first = true;
            foreach (var id in _metaUnlockedRelics)
            {
                if (!first) sb.Append(',');
                first = false;
                AppendJsonString(sb, id);
            }
            sb.Append("]}");
            return sb.ToString();
        }

        public bool LoadMetaUnlocksFromJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                var root = MiniJson.Parse(json) as Dictionary<string, object>;
                if (root == null) return false;
                if (root.TryGetValue("unlockedRelics", out var urObj) && urObj is List<object> urList)
                {
                    foreach (var o in urList)
                    {
                        if (o is string uid && !string.IsNullOrEmpty(uid))
                        {
                            UnlockMetaRelic(uid);
                        }
                    }
                    return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        private List<RelicDef> BuildEligibleShopPool(HashSet<string> excludeIds)
        {
            var pool = new List<RelicDef>();
            for (int i = 0; i < ForgeData.Relics.Length; i++)
            {
                var r = ForgeData.Relics[i];
                if (excludeIds != null && excludeIds.Contains(r.Id)) continue;
                if (!r.IsOriginal) continue;
                if (r.UnlockKind == RelicUnlockKind.Fusion) continue;
                if (r.Id == "dawn_restored_holy_sword") continue;
                if (r.UnlockDay > State.Day) continue;
                if (!IsMetaRelicUnlocked(r)) continue;
                if (r.Id == "dragons_pardon" && State.DragonRage < ForgeData.MaxDragonRage - 1) continue;
                pool.Add(r);
            }
            return pool;
        }

        private static List<RelicDef> FilterByRarity(List<RelicDef> pool, RelicRarity rarity)
        {
            var list = new List<RelicDef>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i].Rarity == rarity) list.Add(pool[i]);
            }
            return list;
        }

        /// <summary>
        /// shopodds.md: "Since November the shop also lowers the weight of a relic that has already turned up
        /// several times the same day". The exact factor is unpublished, so each earlier appearance today
        /// multiplies the relic's weight by ShopRepeatDecayFactor (0.35): weight = 0.35^seenToday.
        /// </summary>
        public const double ShopRepeatDecayFactor = 0.35;

        private string PickWeightedWithSameDayDecay(List<RelicDef> tier)
        {
            if (tier.Count == 1) return tier[0].Id;
            double total = 0;
            var w = new double[tier.Count];
            for (int i = 0; i < tier.Count; i++)
            {
                int seen = 0;
                if (State.ShopSeenToday != null) State.ShopSeenToday.TryGetValue(tier[i].Id, out seen);
                w[i] = Math.Pow(ShopRepeatDecayFactor, Math.Max(0, seen));
                total += w[i];
            }
            if (total <= 0) return tier[_rng.NextInt(tier.Count)].Id;
            double roll = _rng.NextDouble() * total;
            for (int i = 0; i < tier.Count; i++)
            {
                roll -= w[i];
                if (roll < 0) return tier[i].Id;
            }
            return tier[tier.Count - 1].Id;
        }

        private void RecordShopSeenToday()
        {
            if (State.ShopSeenToday == null) State.ShopSeenToday = new Dictionary<string, int>();
            for (int i = 0; i < State.ShopRelics.Count; i++)
            {
                string id = State.ShopRelics[i].RelicId;
                if (string.IsNullOrEmpty(id)) continue;
                State.ShopSeenToday[id] = (State.ShopSeenToday.TryGetValue(id, out int c) ? c : 0) + 1;
            }
        }

        /// <summary>shopodds.md: each of the three cases first rolls a rarity from the day's table,
        /// then picks one relic of that rarity. Falls back Rare→Common→any if the rolled tier is empty.</summary>
        private List<string> PickRandomRelics(int count, HashSet<string> excludeIds)
        {
            var pool = BuildEligibleShopPool(excludeIds);
            var chosen = new List<string>();
            while (chosen.Count < count && pool.Count > 0)
            {
                RelicRarity rarity = ForgeData.RollShopRarity(State.Day, _rng);
                var tier = FilterByRarity(pool, rarity);
                if (tier.Count == 0 && rarity == RelicRarity.Legendary)
                    tier = FilterByRarity(pool, RelicRarity.Rare);
                if (tier.Count == 0 && rarity != RelicRarity.Common)
                    tier = FilterByRarity(pool, RelicRarity.Common);
                if (tier.Count == 0) tier = pool;
                string id = PickWeightedWithSameDayDecay(tier);
                chosen.Add(id);
                for (int i = pool.Count - 1; i >= 0; i--)
                {
                    if (pool[i].Id == id) pool.RemoveAt(i);
                }
            }
            return chosen;
        }

        /// <summary>
        /// Day 1 free starter 3-pick. Drawn strictly without replacement: the pool is de-duplicated by relic ID
        /// first, so the 3 choices are always 3 distinct relic IDs whenever at least 3 eligible relics exist.
        /// </summary>
        private void RollStarterRelics()
        {
            var pool = BuildDistinctStarterPool();
            State.StarterRelicChoices.Clear();
            while (State.StarterRelicChoices.Count < 3 && pool.Count > 0)
            {
                int idx = _rng.NextInt(pool.Count);
                string id = pool[idx];
                pool.RemoveAt(idx);
                if (!State.StarterRelicChoices.Contains(id))
                {
                    State.StarterRelicChoices.Add(id);
                }
            }
        }

        private static List<string> BuildDistinctStarterPool()
        {
            var pool = new List<string>();
            var ids = ForgeData.StarterPoolIds;
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                if (string.IsNullOrEmpty(id) || pool.Contains(id)) continue;
                if (ForgeData.GetRelic(id) == null) continue;
                pool.Add(id);
            }
            return pool;
        }

        /// <summary>Loaded saves: drop duplicate / unknown starter choices so the modal never shows the same relic twice.</summary>
        private static void SanitizeStarterRelicChoices(RunState s)
        {
            if (s == null || s.StarterRelicChoices == null) return;
            var clean = new List<string>();
            for (int i = 0; i < s.StarterRelicChoices.Count && clean.Count < 3; i++)
            {
                string id = s.StarterRelicChoices[i];
                if (string.IsNullOrEmpty(id) || clean.Contains(id)) continue;
                if (ForgeData.GetRelic(id) == null) continue;
                clean.Add(id);
            }
            s.StarterRelicChoices.Clear();
            s.StarterRelicChoices.AddRange(clean);
        }

        private void RollRelicShop()
        {
            var exclude = new HashSet<string>(State.Relics);
            var ids = PickRandomRelics(3, exclude);
            State.ShopRelics.Clear();
            for (int i = 0; i < ids.Count; i++)
            {
                var shopSlot = new ShopRelicSlot { RelicId = ids[i], Bought = false };
                // 削命之刃: each knife shows one result in the shop (which one is rolled when it is stocked)
                if (ids[i] == "fate_carving_knife") shopSlot.DisplayedFateOutcome = 1 + _rng.NextInt(5);
                State.ShopRelics.Add(shopSlot);
            }
            RecordShopSeenToday();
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

            bool inFrenzy = IsFrenzyActiveOn(sw);
            bool shatterImmune = sw.PreheatLeft > 0 || (inFrenzy && !HasRelic("dopamine_syringe"));

            // Base deck ticket counts (not 1000-lot counts)
            int breakTickets = shatterImmune ? 0 : 9;
            int wDamage = 3 + State.OssuaryTicketDamage;
            int wMaintain = 5 + State.OssuaryTicketMaintain;
            int wSuccess = 11 + State.OssuaryTicketSuccess;
            int wGreat = 2 + State.OssuaryTicketGreat;

            // fate_carving_knife permanently removes 1 base ticket of chosen result
            if (State.FateKnifeRemoved == 1) breakTickets = Math.Max(0, breakTickets - 1);
            else if (State.FateKnifeRemoved == 2) wDamage = Math.Max(0, wDamage - 1);
            else if (State.FateKnifeRemoved == 3) wMaintain = Math.Max(0, wMaintain - 1);
            else if (State.FateKnifeRemoved == 4) wSuccess = Math.Max(0, wSuccess - 1);
            else if (State.FateKnifeRemoved == 5) wGreat = Math.Max(0, wGreat - 1);

            if (!shatterImmune)
            {
                if (HasRelic("iron_comb")) breakTickets = Math.Max(0, breakTickets - 1);
                if (HasRelic("iron_hoop")) breakTickets = Math.Max(0, breakTickets - 2);
                if (HasRelic("lifetime_contract")) breakTickets = Math.Max(0, breakTickets - 1);
            }

            if (HasRelic("abyssal_pearl")) { wDamage += 4; wSuccess = Math.Max(0, wSuccess - 4); }
            if (HasRelic("bent_nail")) wSuccess += 4;
            if (HasRelic("golden_nail")) wGreat += 2;
            if (HasRelic("defeated_kings_seal") && sw.StoredGreatLevels >= 10) wGreat += 4;
            if (sw.HungryMolarBuff) wSuccess += 6;
            if (HasRelic("perfect_mana_core") && inFrenzy) wGreat += 10;
            if (HasRelic("worn_whetstone")) { int move = Math.Min(2, wMaintain); wMaintain -= move; wSuccess += move; }
            if (HasRelic("thorn_weight")) { int move = Math.Min(2, wMaintain); wMaintain -= move; wDamage += move; }
            if (HasRelic("sealing_stone")) wMaintain += 2;
            if (HasRelic("blunt_mallet")) { int move = Math.Min(1, wDamage); wDamage -= move; wSuccess += move; }
            if (HasRelic("patient_weight")) { wDamage = Math.Max(0, wDamage - 2); wMaintain += 4; }
            if (HasRelic("royal_spike")) wSuccess += 6;
            if (HasRelic("oracle_die")) wGreat += 4;
            if (HasRelic("eternal_seed")) wMaintain += 2;
            // 镰刀与锤子: every pile's base ticket count = 6 (including Break 9→6)
            if (HasRelic("sickle_and_hammer") && !shatterImmune)
            {
                breakTickets = 6;
                wDamage = 6; wMaintain = 6; wSuccess = 6; wGreat = 6;
            }
            if (sw.BlindDieGreatBoost) wGreat += 3;
            if (sw.ClosedThirdEyeBoost) wSuccess += 8;
            if (HasRelic("kings_empty_cup") && sw.EchoPending > 0) wGreat += sw.EchoPending;
            if (HasRelic("bronze_cog") && sw.BronzeCogSuccesses >= 2) wSuccess += sw.BronzeCogSuccesses / 2;
            // 多巴胺: frenzy keeps Break+Great only (no shatter immunity)
            if (HasRelic("dopamine_syringe") && inFrenzy) { wDamage = 0; wMaintain = 0; wSuccess = 0; }

            if (State.PendingTwoFacedForce)
            {
                if (State.TwoFacedAltarBreak)
                    return new EffectiveProbabilities { Destroy = 1000, Damage = 0, Maintain = 0, Success = 0, GreatSuccess = 0 };
                return new EffectiveProbabilities { Destroy = 0, Damage = 0, Maintain = 0, Success = 0, GreatSuccess = 1000 };
            }

            double p = shatterImmune ? 0.0 : ForgeData.GetBaseBreakRate(sw.Level);
            TicketRow row = ForgeData.AllocateTicketsFromWeights(breakTickets, wDamage, wMaintain, wSuccess, wGreat, p);

            // Relative break reductions applied after ticket allocation
            int destroy = row.Destroy;
            if (!shatterImmune && destroy > 0)
            {
                double mult = 1.0;
                if (HasRelic("black_knot")) mult *= 0.85;
                if (HasRelic("cracked_splice") && sw.DamageStacks > 0)
                    mult *= (1.0 - Math.Min(0.60, sw.DamageStacks * 0.15));
                if (HasRelic("dragonscale_tongs") && sw.Level >= 6) mult *= 0.75;
                if (HasRelic("scorched_charm") && sw.ScorchedStacks > 0)
                    mult *= (1.0 - Math.Min(0.20, (sw.ScorchedStacks % 100) * 0.04));
                if (HasRelic("thrice_forged_crown") && sw.ConsecutiveGreats > 0)
                    mult *= (1.0 - (sw.ConsecutiveGreats >= 3 ? 0.55 : (sw.ConsecutiveGreats >= 2 ? 0.45 : 0.35)));
                if (sw.HeavyPaperweightBoost) mult *= 0.65;
                // 终身契约 −20% break only on dragon/chrysalis-delivered swords
                if (HasRelic("lifetime_contract") && (sw.Source == SwordSource.Dragon || sw.Source == SwordSource.Chrysalis))
                    mult *= 0.80;
                // 多巴胺叠层：每层破坏 −5%，上限 50%
                if (HasRelic("dopamine_syringe") && !inFrenzy && sw.DopamineStacks > 0)
                    mult *= (1.0 - Math.Min(0.50, sw.DopamineStacks * 0.05));
                // 重获黎明的圣剑：继承剑破坏按碎剑等级每级 −1.5%，上限 50%
                if (HasRelic("dawn_restored_holy_sword") && sw.DawnInheritBreakLevels > 0)
                    mult *= (1.0 - Math.Min(0.50, sw.DawnInheritBreakLevels * 0.015));
                if (mult < 1.0)
                {
                    int newDestroy = (int)Math.Round(destroy * mult);
                    int freed = destroy - newDestroy;
                    destroy = newDestroy;
                    // redistribute freed into non-break by current weights
                    int wTot = Math.Max(1, wDamage + wMaintain + wSuccess + wGreat);
                    int dAdd = freed * wDamage / wTot;
                    int mAdd = freed * wMaintain / wTot;
                    int sAdd = freed * wSuccess / wTot;
                    int gAdd = freed - dAdd - mAdd - sAdd;
                    return new EffectiveProbabilities
                    {
                        Destroy = destroy,
                        Damage = row.Damage + dAdd,
                        Maintain = row.Maintain + mAdd,
                        Success = row.Success + sAdd,
                        GreatSuccess = row.GreatSuccess + gAdd
                    };
                }
            }

            return new EffectiveProbabilities
            {
                Destroy = destroy,
                Damage = row.Damage,
                Maintain = row.Maintain,
                Success = row.Success,
                GreatSuccess = row.GreatSuccess
            };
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

        /// <summary>
        /// Displayed gold value (after - before) of the last value bonus another relic gave on the strike being
        /// resolved, for 裂开的双镜. Simulator (js/03q08_bjo8hde.js): mirror copies the last proc whose text starts
        /// with "×" or ends with " G" and whose value rose, i.e. flat AND multiplier value bonuses.
        /// </summary>
        private double _strikeFlatRelicBonus;

        private double GetSwordValueExact(Sword sword)
        {
            if (sword == null) return 0;
            double mult = GetValueMultiplier();
            double gMult = sword.GreatMult <= 0 ? 1.0 : sword.GreatMult;
            double vMult = sword.ValueMult <= 0 ? 1.0 : sword.ValueMult;
            double v = (sword.BaseValue * Math.Pow(mult, sword.Level) + sword.FlatBonusValue) * gMult * vMult;
            if (HasRelic("iron_signet")) v *= 1.25;
            if (HasRelic("dragon_signet") && sword.Level >= 12) v *= 1.5;
            return v;
        }

        /// <summary>Displayed gold gained per +1 FlatBonusValue on this sword.</summary>
        private double FlatToDisplayedScale(Sword sword)
        {
            double gMult = sword.GreatMult <= 0 ? 1.0 : sword.GreatMult;
            double vMult = sword.ValueMult <= 0 ? 1.0 : sword.ValueMult;
            double s = gMult * vMult;
            if (HasRelic("iron_signet")) s *= 1.25;
            if (HasRelic("dragon_signet") && sword.Level >= 12) s *= 1.5;
            return s > 0 ? s : 1.0;
        }

        /// <summary>Runs a relic value change and records its displayed gold gain if the value rose.</summary>
        private void TrackRelicValueBonus(Sword sw, Action apply)
        {
            double before = GetSwordValueExact(sw);
            apply();
            double after = GetSwordValueExact(sw);
            if (after > before + 1e-9) _strikeFlatRelicBonus = after - before;
        }

        /// <summary>
        /// 多巴胺注射器: call when the player lets go of the hammer (or otherwise pauses hammering).
        /// Resets the uninterrupted-strike stacks (speed and break reduction) on every sword.
        /// </summary>
        public ActionResult ReleaseHammer()
        {
            for (int i = 0; i < State.Swords.Count; i++) State.Swords[i].DopamineStacks = 0;
            return ActionResult.Success("停手：多巴胺叠层已重置");
        }

        private void ApplyRelicAfterOutcome(Sword sw, StrikeOutcome outcome, bool inFrenzy, bool isFirstStrikeOnSword, StrikeResult result)
        {
            if (outcome == sw.LastOutcome) sw.ConsecutiveSame++;
            else sw.ConsecutiveSame = 1;

            if (outcome == StrikeOutcome.Maintain)
            {
                sw.ConsecutiveHolds++;
                sw.ConsecutiveGreats = 0;
                if (HasRelic("blind_die")) sw.BlindDieGreatBoost = true;
                if (HasRelic("closed_third_eye")) sw.ClosedThirdEyeBoost = true;
                if (HasRelic("heavy_paperweight")) sw.HeavyPaperweightBoost = true;
                if (HasRelic("chained_hourglass") && !inFrenzy)
                    sw.FrenzyPips = System.Math.Min(GetFrenzyRequiredPips(), sw.FrenzyPips + 1);
                if (HasRelic("sleeping_ember") && _rng.NextDouble() < 0.70)
                {
                    sw.Level += 1; LockFamilyIfReady(sw); sw.NotePeakLevel();
                    result.RelicTriggered = AppendTrigger(result.RelicTriggered, "沉睡余烬：维持 +1 级");
                }
                if (HasRelic("sealing_stone"))
                {
                    sw.SealingStoneHoldCount++;
                    if (sw.SealingStoneHoldCount >= 2)
                    {
                        sw.SealingStoneHoldCount = 0;
                        sw.Level += 1; LockFamilyIfReady(sw); sw.NotePeakLevel();
                        result.RelicTriggered = AppendTrigger(result.RelicTriggered, "封印石：连续维持 +1 级");
                    }
                }
                if (HasRelic("cold_teacup")) TrackRelicValueBonus(sw, () => { sw.ValueMult *= 1.08; });
                if (HasRelic("little_wind_bell")) sw.LittleWindBellStored = System.Math.Min(3, sw.LittleWindBellStored + 1);
                if (HasRelic("kings_empty_cup")) sw.EchoPending += 1;
                if (HasRelic("sealed_heart") && inFrenzy && State.Frenzy.Active) State.Frenzy.TimeLeft += 0.4f;
                if (HasRelic("eternal_seed"))
                {
                    if (sw.SkipNextEternalSeedHold)
                    {
                        sw.SkipNextEternalSeedHold = false;
                    }
                    else
                    {
                        sw.EternalSeedHolds++;
                        if (sw.EternalSeedHolds >= 5 && sw.EternalSeedShields < 2)
                        {
                            sw.EternalSeedHolds = 0;
                            sw.EternalSeedShields++;
                        }
                    }
                }
            }
            else
            {
                sw.ConsecutiveHolds = 0;
                sw.SealingStoneHoldCount = 0;
            }

            if (outcome == StrikeOutcome.Damage)
            {
                sw.ConsecutiveGreats = 0;
                if (HasRelic("blind_die")) sw.BlindDieGreatBoost = true;
                if (HasRelic("cracked_wristwatch") && !inFrenzy)
                    sw.FrenzyPips = System.Math.Min(GetFrenzyRequiredPips(), sw.FrenzyPips + 1);
            }

            if (outcome == StrikeOutcome.Success || outcome == StrikeOutcome.GreatSuccess)
            {
                if (outcome == StrikeOutcome.GreatSuccess) sw.ConsecutiveGreats++;
                else sw.ConsecutiveGreats = 0;

                if (HasRelic("scorched_charm") && !inFrenzy && outcome == StrikeOutcome.Success)
                    sw.ScorchedStacks = System.Math.Min(5, sw.ScorchedStacks + 1);
                if (HasRelic("inspection_stamp")) TrackRelicValueBonus(sw, () => { sw.FlatBonusValue += 180; });
                if (HasRelic("echo_hammer") && _rng.NextDouble() < 0.30)
                {
                    sw.Level += 1; LockFamilyIfReady(sw); sw.NotePeakLevel();
                    result.RelicTriggered = AppendTrigger(result.RelicTriggered, "回响之锤：额外 +1 级");
                }
                if (HasRelic("little_wind_bell") && sw.LittleWindBellStored > 0)
                {
                    int bonus = sw.LittleWindBellStored;
                    sw.Level += bonus; LockFamilyIfReady(sw); sw.NotePeakLevel();
                    sw.LittleWindBellStored = 0;
                    result.RelicTriggered = AppendTrigger(result.RelicTriggered, "小风铃：+" + bonus + " 级");
                }
                if (HasRelic("bronze_cog") && outcome == StrikeOutcome.Success) sw.BronzeCogSuccesses++;
                if (HasRelic("ceaseless_driveshaft") && outcome == StrikeOutcome.Success)
                {
                    sw.CeaselessSuccesses++;
                    if (sw.CeaselessSuccesses >= 2)
                    {
                        sw.CeaselessSuccesses = 0;
                        sw.Level += 2; LockFamilyIfReady(sw); sw.NotePeakLevel();
                        result.RelicTriggered = AppendTrigger(result.RelicTriggered, "永转传动轴：+2 级");
                    }
                }
                if (HasRelic("dragon_heart")) TrackRelicValueBonus(sw, () => { sw.ValueMult *= 1.20; });
                if (HasRelic("interlocking_weights") && sw.LastOutcome == StrikeOutcome.Damage)
                {
                    sw.Level += 2; LockFamilyIfReady(sw); sw.NotePeakLevel();
                    result.RelicTriggered = AppendTrigger(result.RelicTriggered, "咬合砝码：+2 级");
                }
                if (HasRelic("first_brand") && isFirstStrikeOnSword)
                {
                    sw.Level += 3; LockFamilyIfReady(sw); sw.NotePeakLevel();
                    result.RelicTriggered = AppendTrigger(result.RelicTriggered, "初次烙印：+3 级");
                }
            }

            if (outcome == StrikeOutcome.Success || outcome == StrikeOutcome.GreatSuccess || outcome == StrikeOutcome.Maintain || outcome == StrikeOutcome.Damage)
            {
                if (HasRelic("charcoal_pouch") && isFirstStrikeOnSword) { sw.BaseValue += 150; }
                // iron_signet: shelf bonus in GetSwordValue
                if (HasRelic("wax_effigy") && sw.ConsecutiveSame >= 2 && (sw.ConsecutiveSame % 2 == 0))
                    { TrackRelicValueBonus(sw, () => { sw.FlatBonusValue += 300; }); }
                if (HasRelic("bound_idol") && sw.Level >= 4 && (sw.Level % 4 == 0))
                {
                    int thr = sw.Level / 4;
                    int bit = 1 << Math.Min(30, thr);
                    if ((sw.BoundIdolMask & bit) == 0)
                    {
                        sw.BoundIdolMask |= bit;
                        TrackRelicValueBonus(sw, () => { sw.ValueMult *= 1.15; });
                        result.RelicTriggered = AppendTrigger(result.RelicTriggered, "缚神像：+15% 价值");
                    }
                }
// dragon_signet: shelf bonus in GetSwordValue only
            }

            // 多巴胺注射器: outside Frenzy, each uninterrupted strike +1 stack (max 10 = 50%);
            // stacks carry into Frenzy but give no bonus there; letting go of the hammer resets (ReleaseHammer).
            if (HasRelic("dopamine_syringe") && !inFrenzy && outcome != StrikeOutcome.Destroy)
                sw.DopamineStacks = System.Math.Min(10, sw.DopamineStacks + 1);
            // 裂开的双镜: on every 2nd identical result in a row (2nd, 4th, ...), repeat the last value bonus
            // (flat or multiplier) another relic gave on this strike, as the same displayed gold amount.
            // Nothing else paid out -> does nothing.
            if (HasRelic("split_twin_mirror") && sw.ConsecutiveSame >= 2 && sw.ConsecutiveSame % 2 == 0 && _strikeFlatRelicBonus > 0)
            {
                double scale = FlatToDisplayedScale(sw);
                sw.FlatBonusValue += _strikeFlatRelicBonus / scale;
                result.RelicTriggered = AppendTrigger(result.RelicTriggered, "裂开的双镜：重复 +" + ((long)Math.Round(_strikeFlatRelicBonus)) + " G");
            }
            sw.LastOutcome = outcome;
            sw.FirstStrikeDone = true;
            long pv = GetSwordValue(sw);
            sw.PeakValue = System.Math.Max(sw.PeakValue, pv);
            sw.NotePeakLevel();
        }

        public ActionResult PreheatSword()
        {
            var sw = GetSelectedSword();
            if (sw == null) return ActionResult.Fail("当前没有剑");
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
            sw.FrenzyPips = Math.Min(req, sw.FrenzyPips + 3);
            return ActionResult.Success("星屑充能 +3");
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
                PendingInheritPips = State.PendingInheritPips,
                PendingHungryMolar = State.PendingHungryMolar,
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
            State.PendingInheritPips = snap.PendingInheritPips;
            State.PendingHungryMolar = snap.PendingHungryMolar;
            State.Frenzy = snap.Frenzy.Clone();
            State.PendingShatter = null;
            State.PrevStrikeSnapshot = null;

            return ActionResult.Success("悔恨的发条生效：已回溯上一锤结果");
        }

        public StrikeResult StrikeSword(int? forcedRoll = null, bool skipRescuePrompt = false, double? forcedTwinRoll = null, double? forcedOathRoll = null, bool coopSyncResonance = false)
        {
            if (State.PendingShatter != null || State.GameOver || State.Boss.Active)
            {
                return new StrikeResult { Ok = false, Reason = "当前有待处理事件" };
            }

            var sw = GetSelectedSword();
            if (sw == null)
            {
                return new StrikeResult { Ok = false, Reason = "剑架上没有剑" };
            }
            if (!string.IsNullOrEmpty(LocalBlacksmithName) && string.IsNullOrEmpty(sw.ForgedBy))
            {
                sw.ForgedBy = LocalBlacksmithName;
            }

            var snapshot = CaptureStrikeSnapshot();
            _strikeFlatRelicBonus = 0;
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
                State.Stats.FrenziesEntered++;
                if (State.Stats.FrenziesEntered >= 5) UnlockMetaRelic("undying_wick");
            }

            bool inFrenzy = IsFrenzyActiveOn(sw);
            var probs = GetEffectiveTickets(sw);
            if (coopSyncResonance)
            {
                // Co-op Sync Resonance: shift up to 80 tickets from Destroy/Damage/Maintain -> +50 Success, +30 GreatSuccess
                int gainSuccess = 50;
                int gainGreat = 30;
                int need = gainSuccess + gainGreat;
                int d = probs.Destroy;
                int dmg = probs.Damage;
                int m = probs.Maintain;

                int takeD = Math.Min(d, need);
                d -= takeD; need -= takeD;
                int takeDmg = Math.Min(dmg, need);
                dmg -= takeDmg; need -= takeDmg;
                int takeM = Math.Min(m, need);
                m -= takeM; need -= takeM;

                int gained = (gainSuccess + gainGreat) - need;
                int addG = Math.Min(gainGreat, gained);
                int addS = gained - addG;
                probs = new EffectiveProbabilities
                {
                    Destroy = d,
                    Damage = dmg,
                    Maintain = m,
                    Success = probs.Success + addS,
                    GreatSuccess = probs.GreatSuccess + addG
                };
            }
            sw.BlindDieGreatBoost = false;
            sw.ClosedThirdEyeBoost = false;
            sw.HeavyPaperweightBoost = false;
            int roll = forcedRoll.HasValue
                ? Math.Max(0, Math.Min(999, forcedRoll.Value))
                : _rng.NextInt(1000);

            bool isFirstStrikeOnSword = (sw.Strikes == 0);
            if (sw.PreheatLeft > 0) sw.PreheatLeft--;
            sw.Strikes++;
            State.Stats.TotalStrikes++;

            if (inFrenzy)
            {
                State.Frenzy.StrikesInFrenzy++;
                // 铃铛项圈: during Frenzy every strike multiplies sword value by 1.05
                if (HasRelic("bell_collar"))
                {
                    TrackRelicValueBonus(sw, () => { sw.ValueMult *= 1.05; });
                }
            }
            else
            {
                int pipGain = coopSyncResonance ? 2 : 1;
                // 余烬吊坠: first normal strike on a sword grants +2 extra Frenzy pips (total 3 -> 8 strikes to Frenzy)
                if (isFirstStrikeOnSword && HasRelic("ember_locket"))
                {
                    pipGain += 2;
                }
                sw.FrenzyPips = Math.Min(reqPips, sw.FrenzyPips + pipGain);
            }

            StrikeOutcome outcome = StrikeOutcome.Maintain;
            bool usedCrystal = false;
            if (!forcedRoll.HasValue && State.CrystalBallReveal >= 0 && State.CrystalBallReveal <= 4 && State.CrystalBallSwordId == sw.Id)
            {
                string sigNow = TicketSignature(probs);
                if (State.CrystalBallSig != null && State.CrystalBallSig == sigNow)
                {
                    outcome = (StrikeOutcome)State.CrystalBallReveal;
                    usedCrystal = true;
                    // Align reported roll with the revealed band for UI/debug.
                    if (outcome == StrikeOutcome.Destroy) roll = Math.Max(0, probs.Destroy / 2);
                    else if (outcome == StrikeOutcome.Damage) roll = probs.Destroy + Math.Max(0, probs.Damage / 2);
                    else if (outcome == StrikeOutcome.Maintain) roll = probs.Destroy + probs.Damage + Math.Max(0, probs.Maintain / 2);
                    else if (outcome == StrikeOutcome.Success) roll = probs.Destroy + probs.Damage + probs.Maintain + Math.Max(0, probs.Success / 2);
                    else roll = 999;
                }
                // Same sword: consumed or tickets/odds changed -> prediction fades.
                ClearCrystalBallReveal();
            }
            if (!usedCrystal)
            {
                if (roll < probs.Destroy) outcome = StrikeOutcome.Destroy;
                else if (roll < probs.Destroy + probs.Damage) outcome = StrikeOutcome.Damage;
                else if (roll < probs.Destroy + probs.Damage + probs.Maintain) outcome = StrikeOutcome.Maintain;
                else if (roll < probs.Destroy + probs.Damage + probs.Maintain + probs.Success) outcome = StrikeOutcome.Success;
                else outcome = StrikeOutcome.GreatSuccess;
            }

            State.PrevStrikeSnapshot = snapshot;
            string relicTriggered = null;
            bool damageFromProtection = false;
            if (outcome == StrikeOutcome.Destroy && HasRelic("eternal_seed") && sw.EternalSeedShields > 0)
            {
                sw.EternalSeedShields--;
                outcome = StrikeOutcome.Maintain;
                sw.SkipNextEternalSeedHold = true;
                damageFromProtection = true;
                relicTriggered = "永恒之种：碎剑改为维持";
            }

            // Auto shatter-shield relics (exact 1:1 ForgeTax behavior)
            if (outcome == StrikeOutcome.Destroy)
            {
                if (HasRelic("wirebound_scabbard") && !State.WireSheathUsedToday)
                {
                    State.WireSheathUsedToday = true;
                    outcome = StrikeOutcome.Damage;
                    damageFromProtection = true;
                    relicTriggered = "铁丝缠鞘：今日首碎改为损伤！";
                }
                else if (HasRelic("unyielding_cornerstone") && !sw.UnyieldingUsed)
                {
                    sw.UnyieldingUsed = true;
                    outcome = StrikeOutcome.Damage;
                    damageFromProtection = true;
                    relicTriggered = "不倒基石：本剑首碎改为损伤！";
                }
                else if (HasRelic("giants_spine") && State.GiantSpineShields > 0)
                {
                    State.GiantSpineShields--;
                    outcome = StrikeOutcome.Damage;
                    damageFromProtection = true;
                    relicTriggered = "巨人脊骨：护盾将破坏改为损伤！";
                }
                else if (HasRelic("phoenix_ash") && !sw.PhoenixAshUsed)
                {
                    sw.PhoenixAshUsed = true;
                    sw.ValueMult *= 0.70;
                    outcome = StrikeOutcome.Maintain;
                    relicTriggered = "凤凰之灰：取消破坏（剑值 -30%）！";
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
                        PeakValue = sw.PeakValue,
                        InFrenzy = inFrenzy
                    };
                    result.Outcome = StrikeOutcome.PendingShatter;
                    result.SwordLevel = sw.Level;
                    result.SwordValue = GetSwordValue(sw);
                    return result;
                }

                FinalizeShatter(sw, result, inFrenzy);
                return result;
            }

            if (outcome == StrikeOutcome.Damage)
            {
                sw.ConsecutiveSuccesses = 0;
                sw.DamageStacks++;
                if (inFrenzy) State.Frenzy.TookDamage = true;

                // 不屈誓言 (Unbroken Oath): "Each Damage has a 70% chance to grant +1 level" = win the lost level
                // back, "so most Damage results end up costing nothing" (rel/unbroken-oath). Net 0, not net +1.
                bool oathTriggered = false;
                if (HasRelic("unbroken_oath"))
                {
                    double oRoll = forcedOathRoll ?? _rng.NextDouble();
                    if (oRoll < 0.70)
                    {
                        oathTriggered = true;
                        result.RelicTriggered = AppendTrigger(result.RelicTriggered, "不屈誓言：损伤未降级！");
                    }
                }

                if (!oathTriggered && sw.Level > 0)
                {
                    long valBefore = GetSwordValue(sw);
                    sw.Level -= 1;
                    long valAfter = GetSwordValue(sw);
                    // 裂冠: refund 50% of lost level value as flat bonus on sword
                    if (HasRelic("cracked_crown") && valBefore > valAfter)
                    {
                        TrackRelicValueBonus(sw, () => { sw.FlatBonusValue += (valBefore - valAfter) * 0.5; });
                    }
                }

                // 补过的围裙: +300G flat value on every damage
                if (HasRelic("patched_apron"))
                {
                    TrackRelicValueBonus(sw, () => { sw.FlatBonusValue += 300.0; });
                }

                // 败王玉玺: store +1 level for next Great Success (unlimited)
                if (HasRelic("defeated_kings_seal"))
                {
                    sw.StoredGreatLevels++;
                }

                // 巨人脊骨: every 3 non-protection damages stores 1 shield (max 1)
                if (HasRelic("giants_spine") && !damageFromProtection && State.GiantSpineShields < 1)
                {
                    State.GiantSpineCharge++;
                    if (State.GiantSpineCharge >= 3)
                    {
                        State.GiantSpineCharge = 0;
                        State.GiantSpineShields = 1;
                    }
                }

                long postVal = GetSwordValue(sw);
                sw.PeakValue = Math.Max(sw.PeakValue, postVal);
                if (sw.Level > State.Stats.MaxSwordLevel) State.Stats.MaxSwordLevel = sw.Level;
                if (postVal > State.Stats.MaxSwordValue) State.Stats.MaxSwordValue = postVal;
            }
            else if (outcome == StrikeOutcome.Maintain)
            {
                sw.ConsecutiveSuccesses = 0;
                long val = GetSwordValue(sw);
                sw.PeakValue = Math.Max(sw.PeakValue, val);
            }
            else if (outcome == StrikeOutcome.Success)
            {
                sw.Level += 1;
                LockFamilyIfReady(sw);
                sw.ConsecutiveSuccesses++;
                // 双重绳结: every 2nd, 4th, 6th... consecutive Success/Great -> x1.15 value
                if (HasRelic("double_knot") && sw.ConsecutiveSuccesses % 2 == 0)
                {
                    TrackRelicValueBonus(sw, () => { sw.ValueMult *= 1.15; });
                    result.RelicTriggered = AppendTrigger(result.RelicTriggered, "双重绳结：连续成功，价值 ×1.15！");
                }
                long val = GetSwordValue(sw);
                sw.PeakValue = Math.Max(sw.PeakValue, val);
                if (sw.Level > State.Stats.MaxSwordLevel) State.Stats.MaxSwordLevel = sw.Level;
                if (val > State.Stats.MaxSwordValue) State.Stats.MaxSwordValue = val;
            }
            else if (outcome == StrikeOutcome.GreatSuccess)
            {
                int levelGain = (inFrenzy && HasRelic("glass_hourglass")) ? ForgeData.GlassHourglassGreatLevels : 2;
                if (HasRelic("defeated_kings_seal") && sw.StoredGreatLevels > 0)
                {
                    levelGain += sw.StoredGreatLevels;
                    sw.StoredGreatLevels = 0;
                    result.RelicTriggered = AppendTrigger(result.RelicTriggered, "败王玉玺：蓄力释放！");
                }

                sw.Level += levelGain;
                LockFamilyIfReady(sw);
                sw.GreatMult *= ForgeData.GreatSuccessMult / Math.Pow(ForgeData.ValueGrowth, levelGain);
                sw.ConsecutiveSuccesses++;
                if (HasRelic("double_knot") && sw.ConsecutiveSuccesses % 2 == 0)
                {
                    TrackRelicValueBonus(sw, () => { sw.ValueMult *= 1.15; });
                }

                State.Stats.TotalGreat++;
                long val = GetSwordValue(sw);
                sw.PeakValue = Math.Max(sw.PeakValue, val);
                if (sw.Level > State.Stats.MaxSwordLevel) State.Stats.MaxSwordLevel = sw.Level;
                if (val > State.Stats.MaxSwordValue) State.Stats.MaxSwordValue = val;
            }

            State.PendingTwoFacedForce = false;
            ApplyRelicAfterOutcome(sw, outcome, inFrenzy, isFirstStrikeOnSword, result);

            // 双生印: 2% chance on ANY surviving strike to clone the sword
            if (HasRelic("seal_of_twins"))
            {
                double tRoll = forcedTwinRoll ?? _rng.NextDouble();
                if (tRoll < 0.02)
                {
                    var clone = sw.Clone();
                    clone.Id = State.NextSwordId++;
                    clone.OnAltar = false;
                    State.Swords.Add(clone);
                    State.TwinCountToday++;
                    result.Duplicated = true;
                    result.RelicTriggered = AppendTrigger(result.RelicTriggered, "双生印发动：复制了一把一模一样的剑！");
                }
            }

            sw.StrikesResolved++;
            result.SwordLevel = sw.Level;
            result.SwordValue = GetSwordValue(sw);
            return result;
        }

        private static string AppendTrigger(string current, string next)
        {
            return string.IsNullOrEmpty(current) ? next : current + "；" + next;
        }

        /// <summary>Minigame duplication relic: Twin Mold (双剑铸模) - once per day copy 50% of highest sword level to a +0 sword.</summary>
        public ActionResult UseTwinMold(int? targetSwordId = null)
        {
            if (!HasRelic("twin_mold")) return ActionResult.Fail("未持有双剑铸模");
            if (State.TwinMoldUsedToday) return ActionResult.Fail("今日双剑铸模已使用");

            Sword source = null;
            for (int i = 0; i < State.Swords.Count; i++)
            {
                if (source == null || State.Swords[i].Level > source.Level)
                {
                    source = State.Swords[i];
                }
            }
            if (source == null || source.Level < 2) return ActionResult.Fail("需要至少 +2 的剑作为模本");

            Sword target = null;
            for (int i = 0; i < State.Swords.Count; i++)
            {
                var sw = State.Swords[i];
                if (sw.Id == source.Id) continue;
                if (targetSwordId.HasValue && sw.Id != targetSwordId.Value) continue;
                if (sw.Level == 0 && sw.Strikes == 0)
                {
                    target = sw;
                    break;
                }
            }
            if (target == null) return ActionResult.Fail("没有可用的 +0 新剑位");

            int copied = source.Level / 2;
            target.Level = copied;
            LockFamilyIfReady(target);
            target.PeakValue = Math.Max(target.PeakValue, GetSwordValue(target));
            State.TwinMoldUsedToday = true;
            return ActionResult.Success("双剑铸模复制了 +" + copied + " 等级");
        }

        /// <summary>Minigame duplication relic: Mirror Anvil (镜面铁砧) - once per run exact clone (or 50% gold if rack full >= 8).</summary>
        public ActionResult UseMirrorAnvil()
        {
            if (!HasRelic("mirror_anvil")) return ActionResult.Fail("未持有镜面铁砧");
            if (State.MirrorAnvilUsedRun) return ActionResult.Fail("本局镜面铁砧已使用");

            var sw = GetSelectedSword();
            if (sw == null) return ActionResult.Fail("无选中剑");

            State.MirrorAnvilUsedRun = true;
            if (State.Swords.Count >= 8)
            {
                long gold = (long)Math.Round(GetSwordValue(sw) * 0.5);
                State.Gold += gold;
                return ActionResult.Success("剑架已满，镜面铁砧改为折算金币 +" + gold);
            }

            var clone = sw.Clone();
            clone.Id = State.NextSwordId++;
            clone.OnAltar = false;
            State.Swords.Add(clone);
            return ActionResult.Success("镜面铁砧完美复刻 +" + clone.Level + " 剑！");
        }

        public ActionResult RescueShatterWithDragonScale()
        {
            if (State.PendingShatter == null) return ActionResult.Fail("当前没有待碎裂的剑");
            if (GetItemCount("dragon_scale") <= 0) return ActionResult.Fail("裂开的龙鳞不足");

            State.Items["dragon_scale"] = GetItemCount("dragon_scale") - 1;
            State.PendingShatter = null;
            return ActionResult.Success("裂开的龙鳞抵消了破坏！");
        }

        public ActionResult ConfirmPendingShatter()
        {
            if (State.PendingShatter == null) return ActionResult.Fail("当前没有待碎裂的剑");
            Sword sw = null; for (int i = 0; i < State.Swords.Count; i++) { if (State.Swords[i].Id == State.PendingShatter.SwordId) { sw = State.Swords[i]; break; } }
            bool wasFrenzy = State.PendingShatter.InFrenzy;
            State.PendingShatter = null;
            if (sw != null)
            {
                FinalizeShatter(sw, new StrikeResult(), wasFrenzy);
            }
            return ActionResult.Success("剑已碎裂");
        }

        private void FinalizeShatter(Sword sword, StrikeResult result, bool inFrenzy = false)
        {
            State.Stats.TotalShatters++;
            if (State.Stats.TotalShatters >= 10) UnlockMetaRelic("dopamine_syringe");
            if (State.Frenzy.Active && State.Frenzy.SwordId == sword.Id)
            {
                State.Frenzy.Active = false;
                State.Frenzy.SwordId = 0;
            }

            // 送葬人的圣杯: 30% peak value as tribute (40% during Frenzy)
            if (HasRelic("undertakers_chalice") && sword.PeakValue > 0)
            {
                double rate = inFrenzy ? 0.40 : 0.30;
                long residual = (long)Math.Round(sword.PeakValue * rate);
                State.ChaliceTributeToday += residual;
                result.ChaliceTributeAdded = residual;
            }

            if (HasRelic("undertakers_ledger") && sword.PeakLevel >= 7 && State.UndertakerLedgerExtra < 3) State.UndertakerLedgerExtra++;
            if (HasRelic("ossuary_kings_scabbard") && sword.PeakLevel >= 7) {
                var prev = sword.LastOutcome;
                if (sword.StrikesResolved >= 1)
                {
                    if (prev == StrikeOutcome.Damage) State.OssuaryTicketDamage++;
                    else if (prev == StrikeOutcome.Maintain) State.OssuaryTicketMaintain++;
                    else if (prev == StrikeOutcome.Success) State.OssuaryTicketSuccess++;
                    else if (prev == StrikeOutcome.GreatSuccess) State.OssuaryTicketGreat++;
                }
            }
            double inheritRatio = 0.0;
            int inheritPips = 0;
            if (HasRelic("dawn_restored_holy_sword")) { inheritRatio += 0.70; inheritPips += 7; State.PendingDawnBreakLevels = Math.Max(State.PendingDawnBreakLevels, sword.Level); }
            else {
                if (HasRelic("broken_holy_sword")) { inheritRatio += 0.30; inheritPips += 3; }
                if (HasRelic("dawn_scabbard")) { inheritRatio += 0.40; inheritPips += 4; }
            }
            if (inheritRatio > 0 && sword.Level > 0)
            {
                int inherited = Math.Max(1, (int)Math.Floor(sword.Level * inheritRatio));
                State.PendingInheritLevel = Math.Max(State.PendingInheritLevel, inherited);
                State.PendingInheritPips = Math.Max(State.PendingInheritPips, inheritPips);
                result.InheritedLevel = inherited;
            }

            // 饥饿臼齿: +4 or higher sword shatters -> next +0 sword gets lifetime +6 Success deck tickets
            if (HasRelic("hungry_molar") && sword.Level >= 4)
            {
                State.PendingHungryMolar = true;
            }

            State.Swords.RemoveAll(s => s.Id == sword.Id);
            ApplyPendingInheritToExistingUnhammered();

            if (State.Swords.Count > 0)
            {
                State.SelectedSwordId = State.Swords[0].Id;
            }
            else
            {
                State.SelectedSwordId = 0;
            }
        }

        public bool TickFrenzy(float dt)
        {
            if (!State.Frenzy.Active) return false;
            State.Frenzy.TimeLeft -= dt;
            if (State.Frenzy.TimeLeft > 0f) return false;

            State.Frenzy.Active = false;
            int frenzySwordId = State.Frenzy.SwordId;
            State.Frenzy.SwordId = 0;
            State.Frenzy.TimeLeft = 0f;
            if (HasRelic("headless_bell")) {
                var fsw = State.Swords.Find(s => s.Id == frenzySwordId);
                if (fsw != null) { fsw.Level += 2; LockFamilyIfReady(fsw); fsw.NotePeakLevel(); }
            }
            return true;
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

            if (sw == null) return ActionResult.Fail("没有可投入遗物售卖机的剑");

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

            int gained = 1;
            if (HasRelic("collectors_hook") && State.CollectorsHookUsedToday == 0)
            {
                gained = 2; // first sword traded in each day grants 2 sword credits total
                State.CollectorsHookUsedToday = 1;
            }
            State.VendingSwordCoins += gained;
            return ActionResult.Success("已投入 1 把剑，当前剑币：" + State.VendingSwordCoins + (gained > 1 ? "（收账钩子 +" + (gained - 1) + "）" : ""));
        }

        public ActionResult BuyRelic(int slotIndex, string discardRelicId = null)
        {
            if (slotIndex < 0 || slotIndex >= State.ShopRelics.Count)
            {
                return ActionResult.Fail("该货架不存在");
            }
            var slot = State.ShopRelics[slotIndex];
            if (slot.Bought) return ActionResult.Fail("该遗物已售罄");

            var relic = ForgeData.GetRelic(slot.RelicId);
            if (relic == null) return ActionResult.Fail("未知遗物");
            if (HasRelic(relic.Id)) return ActionResult.Fail("已拥有该遗物");

            if (State.VendingSwordCoins < relic.CostSwords)
            {
                return ActionResult.Fail($"剑币不足（需 {relic.CostSwords} 把剑，当前 {State.VendingSwordCoins} 剑币，遗物售卖机不收金币）");
            }

            int maxSlots = ForgeData.GetMaxRelicSlots(State.ExtraRelicSlots);
            if (State.Relics.Count >= maxSlots)
            {
                if (string.IsNullOrEmpty(discardRelicId) || !HasRelic(discardRelicId))
                {
                    return ActionResult.Fail("遗物栏已满（" + maxSlots + "/" + maxSlots + "），需指定要替换的旧遗物");
                }
                State.Relics.Remove(discardRelicId);
            }

            State.VendingSwordCoins -= relic.CostSwords;
            // fate_carving_knife: consume immediately, remove 1 base ticket of displayed result, no slot
            if (relic.Id == "fate_carving_knife")
            {
                slot.Bought = true;
                int shown = slot.DisplayedFateOutcome;
                if (shown < 1 || shown > 5) shown = 1;
                if (State.FateKnifeRemoved == 0) State.FateKnifeRemoved = shown;
                ClearCrystalBallReveal();
                return ActionResult.Success("削命之刃：永久移除展示结果对应的 1 张基础票（不占遗物栏）");
            }
            State.Relics.Add(relic.Id);
            if (relic.Id == "ownerless_crystal_ball") State.CrystalBallCharges = Math.Max(State.CrystalBallCharges, 7);
            if (relic.Id == "chrysalis_on_the_brink") State.ChrysalisDaysLeft = 2;
            if (relic.Id == "two_faced_altar") State.TwoFacedAltarBreak = true;
            MaybeFuseDawnSword();
            slot.Bought = true;
            return ActionResult.Success("获得遗物：" + relic.Name);
        }

        
        public ActionResult DiscardTwoFacedAltar()
        {
            if (!HasRelic("two_faced_altar")) return ActionResult.Fail("未持有双面祭坛");
            State.Relics.Remove("two_faced_altar");
            State.PendingTwoFacedForce = true;
            ClearCrystalBallReveal();
            string shown = State.TwoFacedAltarBreak ? "破坏" : "大成功";
            return ActionResult.Success("双面祭坛已丢弃：下一锤强制为" + shown);
        }

        public ActionResult DiscardRelic(string relicId)
        {
            if (string.IsNullOrEmpty(relicId) || !HasRelic(relicId)) return ActionResult.Fail("未持有该遗物");
            if (relicId == "two_faced_altar") return DiscardTwoFacedAltar();
            RelicDef def = ForgeData.GetRelic(relicId);
            State.Relics.Remove(relicId);
            ClearCrystalBallReveal();
            return ActionResult.Success("已丢弃遗物：" + (def != null ? def.Name : relicId));
        }

        private static string TicketSignature(EffectiveProbabilities p)
        {
            return p.Destroy + "," + p.Damage + "," + p.Maintain + "," + p.Success + "," + p.GreatSuccess;
        }

        public static string FormatOutcomeName(StrikeOutcome outcome)
        {
            switch (outcome)
            {
                case StrikeOutcome.Destroy: return "破坏";
                case StrikeOutcome.Damage: return "损伤";
                case StrikeOutcome.Maintain: return "维持";
                case StrikeOutcome.Success: return "成功";
                case StrikeOutcome.GreatSuccess: return "大成功";
                default: return outcome.ToString();
            }
        }

        /// <summary>True when a pending crystal-ball reveal is still valid for the given sword on the anvil.</summary>
        public bool HasValidCrystalBallRevealFor(Sword sw)
        {
            if (sw == null || sw.OnAltar) return false;
            if (State.CrystalBallReveal < 0 || State.CrystalBallReveal > 4) return false;
            if (State.CrystalBallSwordId != sw.Id) return false;
            if (string.IsNullOrEmpty(State.CrystalBallSig)) return false;
            return State.CrystalBallSig == TicketSignature(GetEffectiveTickets(sw));
        }

        public ActionResult UseCrystalBall()
        {
            if (!HasRelic("ownerless_crystal_ball")) return ActionResult.Fail("未持有失主的水晶球");
            if (State.CrystalBallCharges <= 0) return ActionResult.Fail("水晶球次数用尽");
            var sw = GetSelectedSword();
            if (sw == null) return ActionResult.Fail("铁砧上没有选中的剑");
            if (sw.OnAltar) return ActionResult.Fail("剑已在贡台上，请先放回铁砧");
            State.CrystalBallCharges--;
            var probs = GetEffectiveTickets(sw);
            // Reveal IS the next strike result for this sword on the anvil: sample once now and bind it.
            int roll = _rng.NextInt(1000);
            StrikeOutcome revealed;
            if (roll < probs.Destroy) revealed = StrikeOutcome.Destroy;
            else if (roll < probs.Destroy + probs.Damage) revealed = StrikeOutcome.Damage;
            else if (roll < probs.Destroy + probs.Damage + probs.Maintain) revealed = StrikeOutcome.Maintain;
            else if (roll < probs.Destroy + probs.Damage + probs.Maintain + probs.Success) revealed = StrikeOutcome.Success;
            else revealed = StrikeOutcome.GreatSuccess;
            State.CrystalBallReveal = (int)revealed;
            State.CrystalBallSig = TicketSignature(probs);
            State.CrystalBallSwordId = sw.Id;
            return ActionResult.Success("水晶球揭示：" + FormatOutcomeName(revealed) + "（剩余 " + State.CrystalBallCharges + " 次）");
        }

        /// <summary>Invalidate a pending crystal-ball reveal (tickets/odds changed, or consumed).</summary>
        public void ClearCrystalBallReveal()
        {
            State.CrystalBallReveal = -1;
            State.CrystalBallSig = null;
            State.CrystalBallSwordId = 0;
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

            if (State.WornVoucherRerollsLeft > 0) {
                State.WornVoucherRerollsLeft--;
                RollRelicShop();
                return ActionResult.Success("磨旧的兑换券：免费刷新");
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
            long target = GetEffectiveTributeTarget(State.Day);
            if (HasRelic("lifetime_contract")) target = (long)Math.Round(target * 0.70);
            if (State.RoyalChangeCredit > 0)
            {
                target = Math.Max(0, target - (long)State.RoyalChangeCredit);
            } double goldMult = 1.0;
            long goldReward = (long)Math.Round(altarSwordValue * goldMult);
            long shortfall = Math.Max(0, target - totalTribute);
            bool willSave = false;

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
            if (State.PendingShatter != null || State.GameOver || State.Boss.Active)
            {
                return new BellSettlementResult { Ok = false, Reason = "当前无法敲钟" };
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
                if (sum.Met)
                {
                    if (sum.Target > 0 && sum.TotalTribute >= sum.Target * 5)
                        UnlockMetaRelic("royal_change");
                    if (State.DragonRage == ForgeData.MaxDragonRage - 1)
                        UnlockMetaRelic("dragons_pardon");
                    if (State.EndlessMode)
                    {
                        State.Stats.EndlessTributesMet++;
                        if (State.Stats.EndlessTributesMet >= 3)
                            UnlockMetaRelic("lifetime_contract");
                    }
                }
                if (HasRelic("tax_tally"))
                {
                    State.TaxTallyCredits += 1;
                    State.VendingSwordCoins += 1;
                }
                // consume prior royal credit that reduced this target; bank new excess
                State.RoyalChangeCredit = 0;
                if (HasRelic("royal_change") && sum.TotalTribute > sum.Target)
                {
                    State.RoyalChangeCredit = (sum.TotalTribute - sum.Target) * 0.5;
                }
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
                if (HasRelic("dragons_pardon") && !State.DragonsPardonUsed)
                {
                    TryConsumeDragonsPardon(); // rage 3 -> 2 ("lower Rage by 1")
                    State.DragonRage = ForgeData.MaxDragonRage - 1;
                }
                else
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
            State.TwinMoldUsedToday = false;
            State.TwinCountToday = 0;
            State.RerollsToday = 0;
            State.AdRerollUsedToday = false;
            State.AdRescueUsedToday = false;
            State.PrevStrikeSnapshot = null;
            if (State.ShopSeenToday != null) State.ShopSeenToday.Clear();

            int morning = ForgeData.DailyMorningSwords;
            if (HasRelic("supply_permit")) morning += 1;
            morning += State.ExtraSwordsTomorrow; State.ExtraSwordsTomorrow = 0;
            if (State.UndertakerLedgerExtra > 0) { morning += State.UndertakerLedgerExtra; State.UndertakerLedgerExtra = 0; }
            DeliverMorningSwords(morning);
            RollRelicShop();
            if (HasRelic("worn_voucher")) State.WornVoucherRerollsLeft = 2;
            State.CollectorsHookUsedToday = 0;
            State.PendingTwoFacedForce = false;
            if (HasRelic("two_faced_altar")) State.TwoFacedAltarBreak = !State.TwoFacedAltarBreak;
            if (HasRelic("ownerless_crystal_ball") && State.CrystalBallCharges < 7) State.CrystalBallCharges++;
            if (HasRelic("chrysalis_on_the_brink") && State.ChrysalisDaysLeft > 0)
            {
                State.ChrysalisDaysLeft--;
                if (State.ChrysalisDaysLeft <= 0)
                {
                    DeliverMorningSwords(3, SwordSource.Chrysalis);
                    State.Relics.Remove("chrysalis_on_the_brink");
                }
            }
            if (HasRelic("wandering_ghosts_ledger")) State.MerchantExtraOffers = 2;

            // Ghost Merchant visits every 3 days (Day 3, 6, 9, ...)
            if (State.Day % 3 == 0)
            {
                State.GhostMerchant.DisplaySlots = 4 + (State.MerchantExtraOffers > 0 ? State.MerchantExtraOffers : 0);
                State.MerchantExtraOffers = 0;
                RollGhostMerchantOffers();
            }
            else
            {
                State.GhostMerchant.Active = false;
                State.GhostMerchant.Stock.Clear();
                State.GhostMerchant.Offers.Clear();
            }

            State.Phase = State.EndlessMode ? GamePhase.Endless : GamePhase.Workshop;
        }

        // -------------------- Ghost Merchant --------------------

        private static bool IsGhostTicket(string id)
        {
            return id == "ticket_damage" || id == "ticket_hold" || id == "ticket_success" || id == "ticket_great";
        }

        /// <summary>
        /// Build random display offers for this visit (merchant.md).
        /// Assumption when original odds are unpublished: equal weight among eligible non-ticket
        /// items; at most one ticket type per visit (day 6+); credit stand is an independent extra
        /// slot on top of the normal 4/6 from day 18 until bought (5 / 7 offers); fill remaining slots without replacement then with
        /// replacement from consumables/sword.
        /// </summary>
        private void RollGhostMerchantOffers()
        {
            State.GhostMerchant.Active = true;
            State.GhostMerchant.Stock.Clear();
            State.GhostMerchant.Offers.Clear();
            State.GhostTicketBoughtThisVisit = false;

            int slots = Math.Max(1, State.GhostMerchant.DisplaySlots);
            var offers = new List<string>();

            // merchant.md: "From day 18 the Credit Stand gets its own slot until bought."
            // The credit stand is appended AFTER the normal slots offers are filled (see below).
            bool hasCredit = State.ExtraRelicSlots > 0 || GetItemCount("credit_stand") > 0;
            bool creditExtraSlot = ForgeData.IsGhostItemUnlocked("credit_stand", State.Day) && !hasCredit;

            // Day 3 first visit guarantees dragon_scale and regret_clock (tbl_quota).
            if (State.Day == 3)
            {
                if (offers.Count < slots && ForgeData.IsGhostItemUnlocked("dragon_scale", State.Day)) offers.Add("dragon_scale");
                if (offers.Count < slots && ForgeData.IsGhostItemUnlocked("regret_clock", State.Day)) offers.Add("regret_clock");
            }

            var pool = new List<string>();
            for (int i = 0; i < ForgeData.GhostItems.Length; i++)
            {
                var item = ForgeData.GhostItems[i];
                if (!ForgeData.IsGhostItemUnlocked(item.Id, State.Day)) continue;
                if (item.Id == "credit_stand") continue;
                if (IsGhostTicket(item.Id)) continue;
                if (offers.Contains(item.Id)) continue;
                pool.Add(item.Id);
            }
            // Add exactly one random unlocked ticket type into the pool as a single option.
            string[] tickets = { "ticket_damage", "ticket_hold", "ticket_success", "ticket_great" };
            var unlockedTickets = new List<string>(tickets.Length);
            for (int i = 0; i < tickets.Length; i++)
            {
                if (ForgeData.IsGhostItemUnlocked(tickets[i], State.Day))
                    unlockedTickets.Add(tickets[i]);
            }
            if (unlockedTickets.Count > 0)
                pool.Add(unlockedTickets[_rng.NextInt(unlockedTickets.Count)]);

            // Shuffle pool and draw without replacement (never duplicate offers / never share stock across slots).
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = _rng.NextInt(i + 1);
                string tmp = pool[i];
                pool[i] = pool[j];
                pool[j] = tmp;
            }

            for (int i = 0; i < pool.Count && offers.Count < slots; i++)
            {
                if (!offers.Contains(pool[i]))
                    offers.Add(pool[i]);
            }

            State.GhostMerchant.Offers.Clear();
            if (creditExtraSlot && !offers.Contains("credit_stand"))
                offers.Add("credit_stand");

            for (int i = 0; i < offers.Count; i++)
            {
                string id = offers[i];
                State.GhostMerchant.Offers.Add(id);
                int add = 1;
                var def = ForgeData.GetGhostItem(id);
                if (def != null && def.BaseStock > 1 && !IsGhostTicket(id) && id != "credit_stand")
                    add = def.BaseStock;
                State.GhostMerchant.Stock[id] = add;
            }
        }

        public ActionResult BuyGhostItem(int index)
        {
            if (!State.GhostMerchant.Active) return ActionResult.Fail("幽灵商人今日未到访");
            if (index < 0 || index >= State.GhostMerchant.Offers.Count)
            {
                return ActionResult.Fail("该商品不存在");
            }
            return BuyGhostItemById(State.GhostMerchant.Offers[index]);
        }

        public ActionResult BuyGhostItemById(string itemId)
        {
            if (!State.GhostMerchant.Active) return ActionResult.Fail("幽灵商人今日未到访");
            var item = ForgeData.GetGhostItem(itemId);
            if (item == null) return ActionResult.Fail("未知商品");

            int left = State.GhostMerchant.Stock.TryGetValue(itemId, out int s) ? s : 0;
            if (left <= 0) return ActionResult.Fail("已售罄");

            if (!ForgeData.IsGhostItemUnlocked(itemId, State.Day))
                return ActionResult.Fail($"{item.Name}将于第 {item.UnlockDay} 天解锁");

            long price = ForgeData.GetGhostItemPrice(item, State.Day);
            if (HasRelic("underworld_regular_pass")) price = (long)Math.Round(price * 0.65);
            if (State.Gold < price) return ActionResult.Fail($"金币不足（需 {price} G）");

            if (IsGhostTicket(itemId) && State.GhostTicketBoughtThisVisit)
                return ActionResult.Fail("每次来访只能购买 1 张签牌");

            State.Gold -= price;
            State.GhostMerchant.Stock[itemId] = left - 1;

            if (itemId == "basic_iron_sword")
            {
                // Basic Iron Sword (+0 delivered-line sword; ValueMult 1.0, not Dragon/Chrysalis)
                SpawnNewSword(0, null, SwordSource.Delivered, null, null, SwordFamily.Basic);
                if (HasRelic("underworld_regular_pass"))
                {
                    State.TwinCountToday++;
                    if (State.TwinCountToday >= 2)
                    {
                        SpawnNewSword(0, null, SwordSource.Delivered, null, null, SwordFamily.Basic);
                        State.TwinCountToday = 0;
                    }
                }
            }
            else if (itemId == "merchant_sword" || itemId == "iron_blank")
            {
                // Merchant swords: WorldTree/Fishblade/Funerary; SwordForms.BaseValueForSource(Merchant) = 640 (2x ordinary).
                SpawnNewSword(0, null, SwordSource.Merchant);
                if (HasRelic("underworld_regular_pass"))
                {
                    State.TwinCountToday++;
                    if (State.TwinCountToday >= 2)
                    {
                        SpawnNewSword(0, null, SwordSource.Merchant);
                        State.TwinCountToday = 0;
                    }
                }
            }
            else if (itemId == "refined_blank")
            {
                SpawnNewSword(3, null, SwordSource.Merchant);
            }
            else if (itemId == "ticket_damage")
            {
                State.OssuaryTicketDamage++;
                State.GhostTicketBoughtThisVisit = true;
            }
            else if (itemId == "ticket_hold")
            {
                State.OssuaryTicketMaintain++;
                State.GhostTicketBoughtThisVisit = true;
            }
            else if (itemId == "ticket_success")
            {
                State.OssuaryTicketSuccess++;
                State.GhostTicketBoughtThisVisit = true;
            }
            else if (itemId == "ticket_great")
            {
                State.OssuaryTicketGreat++;
                State.GhostTicketBoughtThisVisit = true;
            }
            else if (itemId == "credit_stand")
            {
                if (State.ExtraRelicSlots < 1)
                    State.ExtraRelicSlots = 1;
                State.Items[itemId] = GetItemCount(itemId) + 1;
                // Remove remaining credit_stand offers this visit
                for (int i = State.GhostMerchant.Offers.Count - 1; i >= 0; i--)
                {
                    if (State.GhostMerchant.Offers[i] == "credit_stand")
                        State.GhostMerchant.Offers.RemoveAt(i);
                }
                State.GhostMerchant.Stock["credit_stand"] = 0;
            }
            else
            {
                State.Items[itemId] = GetItemCount(itemId) + 1;
            }

            // Achievement "I'll Take Everything": buy all stock during one merchant visit -> unlock Wandering Ghost's Ledger.
            if (State.GhostMerchant.Stock.Count > 0)
            {
                bool allSoldOut = true;
                foreach (var kv in State.GhostMerchant.Stock)
                {
                    if (kv.Value > 0) { allSoldOut = false; break; }
                }
                if (allSoldOut) UnlockMetaRelic("wandering_ghosts_ledger");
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
                Shield = HasRelic("undertakers_chalice") ? 150 : 0,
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
                UnlockMetaRelic("sickle_and_hammer");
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

        /// <summary>
        /// Advances the Day 24 dragon fight clock (dragon attacks, 120 s timer).
        /// The Workshop must call this every frame while State.Boss.Active (UI follow-up).
        /// </summary>
        public void TickDragonBoss(float dt)
        {
            if (!State.Boss.Active || State.Boss.Victory || State.Boss.Defeat) return;
            TickBoss(dt);
        }

        /// <summary>
        /// 巨龙赦免状: "Prevent death once, lower Rage by 1, then vanish" — also covers the dragon fight.
        /// Returns true if a held, unused pardon absorbed the death.
        /// </summary>
        private bool TryConsumeDragonsPardon()
        {
            if (!HasRelic("dragons_pardon") || State.DragonsPardonUsed) return false;
            State.DragonsPardonUsed = true;
            State.Relics.Remove("dragons_pardon");
            State.DragonRage = Math.Max(0, State.DragonRage - 1);
            return true;
        }

        /// <summary>Boss defeat: pardon restarts the fight (rematch with the same sword, full HP and timer); otherwise game over.</summary>
        private void ResolveBossDefeat()
        {
            var b = State.Boss;
            if (TryConsumeDragonsPardon())
            {
                b.Active = true;
                b.Defeat = false;
                b.PlayerHp = b.PlayerMaxHp;
                b.TimeLeft = 120f;
                b.DragonAtkTimer = 2.8f;
                State.GameOver = false;
                State.Phase = GamePhase.DragonBoss;
                return;
            }
            b.Active = false;
            b.Defeat = true;
            State.GameOver = true;
            State.Phase = GamePhase.GameOver;
        }

        private void TickBoss(float dt)
        {
            var b = State.Boss;
            if (b.UltCooldown > 0f) b.UltCooldown = Math.Max(0f, b.UltCooldown - dt);

            b.TimeLeft -= dt;
            if (b.TimeLeft <= 0f)
            {
                ResolveBossDefeat();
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
                    ResolveBossDefeat();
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

        public const int CurrentSaveVersion = 2;

        public string SaveToJson()
        {
            var sb = new StringBuilder(4096);
            var ic = CultureInfo.InvariantCulture;
            sb.Append('{');
            sb.Append("\"saveVersion\":").Append(CurrentSaveVersion);
            sb.Append(",\"day\":").Append(State.Day);
            sb.Append(",\"calendarStartDate\":"); AppendJsonString(sb, State.CalendarStartDate ?? "");
            sb.Append(",\"phase\":").Append((int)State.Phase);
            sb.Append(",\"gold\":").Append(State.Gold);
            sb.Append(",\"dragonRage\":").Append(State.DragonRage);
            sb.Append(",\"nextSwordId\":").Append(State.NextSwordId);
            sb.Append(",\"selectedSwordId\":").Append(State.SelectedSwordId);
            sb.Append(",\"vendingSwordCoins\":").Append(State.VendingSwordCoins);
            sb.Append(",\"rerollsToday\":").Append(State.RerollsToday);
            sb.Append(",\"adRerollUsedToday\":").Append(State.AdRerollUsedToday ? "true" : "false");
            sb.Append(",\"adRescueUsedToday\":").Append(State.AdRescueUsedToday ? "true" : "false");
            sb.Append(",\"adRageForgiveUsedInRun\":").Append(State.AdRageForgiveUsedInRun ? "true" : "false");
            sb.Append(",\"chaliceTributeToday\":").Append(State.ChaliceTributeToday);
            sb.Append(",\"giantSpineCharge\":").Append(State.GiantSpineCharge);
            sb.Append(",\"giantSpineShields\":").Append(State.GiantSpineShields);
            sb.Append(",\"wireSheathUsedToday\":").Append(State.WireSheathUsedToday ? "true" : "false");
            sb.Append(",\"twinCountToday\":").Append(State.TwinCountToday);
            sb.Append(",\"wornVoucherRerollsLeft\":").Append(State.WornVoucherRerollsLeft);
            sb.Append(",\"collectorsHookUsedToday\":").Append(State.CollectorsHookUsedToday);
            sb.Append(",\"extraSwordsTomorrow\":").Append(State.ExtraSwordsTomorrow);
            sb.Append(",\"undertakerLedgerExtra\":").Append(State.UndertakerLedgerExtra);
            sb.Append(",\"dragonsPardonUsed\":").Append(State.DragonsPardonUsed ? "true" : "false");
            sb.Append(",\"ossuaryTicketDamage\":").Append(State.OssuaryTicketDamage);
            sb.Append(",\"ossuaryTicketMaintain\":").Append(State.OssuaryTicketMaintain);
            sb.Append(",\"ossuaryTicketSuccess\":").Append(State.OssuaryTicketSuccess);
            sb.Append(",\"ossuaryTicketGreat\":").Append(State.OssuaryTicketGreat);
            sb.Append(",\"fateKnifeRemoved\":").Append(State.FateKnifeRemoved);
            sb.Append(",\"merchantExtraOffers\":").Append(State.MerchantExtraOffers);
            sb.Append(",\"extraRelicSlots\":").Append(State.ExtraRelicSlots);
            sb.Append(",\"ghostTicketBought\":").Append(State.GhostTicketBoughtThisVisit ? "true" : "false");
            sb.Append(",\"royalChangeCredit\":"); AppendDouble(sb, State.RoyalChangeCredit, ic);
            sb.Append(",\"taxTallyCredits\":").Append(State.TaxTallyCredits);
            sb.Append(",\"chrysalisDaysLeft\":").Append(State.ChrysalisDaysLeft);
            sb.Append(",\"twoFacedAltarBreak\":").Append(State.TwoFacedAltarBreak ? "true" : "false");
            sb.Append(",\"pendingTwoFacedForce\":").Append(State.PendingTwoFacedForce ? "true" : "false");
            sb.Append(",\"crystalBallCharges\":").Append(State.CrystalBallCharges);
            sb.Append(",\"crystalBallReveal\":").Append(State.CrystalBallReveal);
            sb.Append(",\"crystalBallSig\":"); AppendJsonString(sb, State.CrystalBallSig ?? "");
            sb.Append(",\"crystalBallSwordId\":").Append(State.CrystalBallSwordId);
            sb.Append(",\"splitTwinMirrorCount\":").Append(State.SplitTwinMirrorCount);
            sb.Append(",\"lastRelicValueBonus\":"); AppendDouble(sb, State.LastRelicValueBonus, ic);
            sb.Append(",\"smithWillLeft\":").Append(State.SmithWillLeft);
            sb.Append(",\"pendingInheritLevel\":").Append(State.PendingInheritLevel);
            sb.Append(",\"pendingInheritPips\":").Append(State.PendingInheritPips);
            sb.Append(",\"pendingDawnBreakLevels\":").Append(State.PendingDawnBreakLevels);
            sb.Append(",\"pendingHungryMolar\":").Append(State.PendingHungryMolar ? "true" : "false");
            sb.Append(",\"twinMoldUsedToday\":").Append(State.TwinMoldUsedToday ? "true" : "false");
            sb.Append(",\"mirrorAnvilUsedRun\":").Append(State.MirrorAnvilUsedRun ? "true" : "false");
            sb.Append(",\"dragonDefeated\":").Append(State.DragonDefeated ? "true" : "false");
            sb.Append(",\"endlessMode\":").Append(State.EndlessMode ? "true" : "false");
            sb.Append(",\"gameOver\":").Append(State.GameOver ? "true" : "false");

            sb.Append(",\"relics\":");
            AppendStringList(sb, State.Relics);

            sb.Append(",\"starterRelics\":");
            AppendStringList(sb, State.StarterRelicChoices);

            sb.Append(",\"shopRelics\":[");
            if (State.ShopRelics != null)
            {
                for (int i = 0; i < State.ShopRelics.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    var slot = State.ShopRelics[i];
                    sb.Append("{\"id\":");
                    AppendJsonString(sb, slot != null ? slot.RelicId : "");
                    sb.Append(",\"bought\":").Append(slot != null && slot.Bought ? "true" : "false");
                    sb.Append(",\"fate\":").Append(slot != null ? slot.DisplayedFateOutcome : 0).Append('}');
                }
            }
            sb.Append(']');

            sb.Append(",\"swords\":[");
            if (State.Swords != null)
            {
                for (int i = 0; i < State.Swords.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    AppendSwordJson(sb, State.Swords[i], ic);
                }
            }
            sb.Append(']');

            sb.Append(",\"items\":");
            AppendStringIntDict(sb, State.Items);

            sb.Append(",\"stats\":");
            AppendRunStatsJson(sb, State.Stats);

            sb.Append(",\"frenzy\":");
            AppendFrenzyJson(sb, State.Frenzy, ic);

            var gm = State.GhostMerchant ?? new GhostMerchantState();
            sb.Append(",\"ghostActive\":").Append(gm.Active ? "true" : "false");
            sb.Append(",\"ghostDisplaySlots\":").Append(gm.DisplaySlots);
            sb.Append(",\"ghostStock\":");
            AppendStringIntDict(sb, gm.Stock);
            sb.Append(",\"ghostOffers\":");
            AppendStringList(sb, gm.Offers);

            sb.Append(",\"shopSeenToday\":");
            AppendStringIntDict(sb, State.ShopSeenToday);

            sb.Append(",\"unlockedRelics\":");
            AppendStringList(sb, State.UnlockedRelics);

            var boss = State.Boss ?? new DragonBossState();
            sb.Append(",\"boss\":{");
            sb.Append("\"active\":").Append(boss.Active ? "true" : "false");
            sb.Append(",\"victory\":").Append(boss.Victory ? "true" : "false");
            sb.Append(",\"defeat\":").Append(boss.Defeat ? "true" : "false");
            sb.Append(",\"hp\":").Append(boss.Hp);
            sb.Append(",\"maxHp\":").Append(boss.MaxHp);
            sb.Append(",\"playerHp\":").Append(boss.PlayerHp);
            sb.Append(",\"playerMaxHp\":").Append(boss.PlayerMaxHp);
            sb.Append(",\"shield\":").Append(boss.Shield);
            sb.Append(",\"dragonAtkTimer\":"); AppendFloat(sb, boss.DragonAtkTimer, ic);
            sb.Append(",\"timeLeft\":"); AppendFloat(sb, boss.TimeLeft, ic);
            sb.Append(",\"swordId\":").Append(boss.SwordId);
            sb.Append(",\"ultCooldown\":"); AppendFloat(sb, boss.UltCooldown, ic);
            sb.Append(",\"slashes\":").Append(boss.Slashes);
            sb.Append(",\"totalDamage\":").Append(boss.TotalDamage);
            sb.Append('}');

            if (State.PendingShatter != null)
            {
                sb.Append(",\"pendingShatter\":");
                AppendPendingShatterJson(sb, State.PendingShatter);
            }
            else
            {
                sb.Append(",\"pendingShatter\":null");
            }

            if (State.PrevStrikeSnapshot != null)
            {
                sb.Append(",\"prevStrikeSnapshot\":");
                AppendStrikeSnapshotJson(sb, State.PrevStrikeSnapshot, ic);
            }
            else
            {
                sb.Append(",\"prevStrikeSnapshot\":null");
            }

            sb.Append('}');
            return sb.ToString();
        }

        private static void AppendSwordJson(StringBuilder sb, Sword s, CultureInfo ic)
        {
            if (s == null) { sb.Append("null"); return; }
            sb.Append('{');
            sb.Append("\"id\":").Append(s.Id);
            sb.Append(",\"level\":").Append(s.Level);
            sb.Append(",\"peakLevel\":").Append(s.PeakLevel);
            sb.Append(",\"baseValue\":").Append(s.BaseValue);
            sb.Append(",\"flatBonusValue\":"); AppendDouble(sb, s.FlatBonusValue, ic);
            sb.Append(",\"greatMult\":"); AppendDouble(sb, s.GreatMult, ic);
            sb.Append(",\"valueMult\":"); AppendDouble(sb, s.ValueMult, ic);
            sb.Append(",\"strikes\":").Append(s.Strikes);
            sb.Append(",\"preheated\":").Append(s.Preheated ? "true" : "false");
            sb.Append(",\"preheatLeft\":").Append(s.PreheatLeft);
            sb.Append(",\"frenzyPips\":").Append(s.FrenzyPips);
            sb.Append(",\"damageStacks\":").Append(s.DamageStacks);
            sb.Append(",\"storedGreatLevels\":").Append(s.StoredGreatLevels);
            sb.Append(",\"consecutiveSuccesses\":").Append(s.ConsecutiveSuccesses);
            sb.Append(",\"phoenixAshUsed\":").Append(s.PhoenixAshUsed ? "true" : "false");
            sb.Append(",\"unyieldingUsed\":").Append(s.UnyieldingUsed ? "true" : "false");
            sb.Append(",\"hungryMolarBuff\":").Append(s.HungryMolarBuff ? "true" : "false");
            sb.Append(",\"blindDieGreatBoost\":").Append(s.BlindDieGreatBoost ? "true" : "false");
            sb.Append(",\"closedThirdEyeBoost\":").Append(s.ClosedThirdEyeBoost ? "true" : "false");
            sb.Append(",\"heavyPaperweightBoost\":").Append(s.HeavyPaperweightBoost ? "true" : "false");
            sb.Append(",\"scorchedStacks\":").Append(s.ScorchedStacks);
            sb.Append(",\"consecutiveGreats\":").Append(s.ConsecutiveGreats);
            sb.Append(",\"consecutiveHolds\":").Append(s.ConsecutiveHolds);
            sb.Append(",\"consecutiveSame\":").Append(s.ConsecutiveSame);
            sb.Append(",\"lastOutcome\":").Append((int)s.LastOutcome);
            sb.Append(",\"littleWindBellStored\":").Append(s.LittleWindBellStored);
            sb.Append(",\"sealingStoneHoldCount\":").Append(s.SealingStoneHoldCount);
            sb.Append(",\"bronzeCogSuccesses\":").Append(s.BronzeCogSuccesses);
            sb.Append(",\"ceaselessSuccesses\":").Append(s.CeaselessSuccesses);
            sb.Append(",\"eternalSeedHolds\":").Append(s.EternalSeedHolds);
            sb.Append(",\"eternalSeedShields\":").Append(s.EternalSeedShields);
            sb.Append(",\"firstStrikeDone\":").Append(s.FirstStrikeDone ? "true" : "false");
            sb.Append(",\"boundIdolTriggered\":").Append(s.BoundIdolTriggered ? "true" : "false");
            sb.Append(",\"dopamineStacks\":").Append(s.DopamineStacks);
            sb.Append(",\"dawnInheritBreakLevels\":").Append(s.DawnInheritBreakLevels);
            sb.Append(",\"boundIdolMask\":").Append(s.BoundIdolMask);
            sb.Append(",\"strikesResolved\":").Append(s.StrikesResolved);
            sb.Append(",\"skipNextEternalSeedHold\":").Append(s.SkipNextEternalSeedHold ? "true" : "false");
            sb.Append(",\"echoPending\":").Append(s.EchoPending);
            sb.Append(",\"peakValue\":").Append(s.PeakValue);
            sb.Append(",\"onAltar\":").Append(s.OnAltar ? "true" : "false");
            sb.Append(",\"inherited\":").Append(s.Inherited ? "true" : "false");
            sb.Append(",\"source\":").Append((int)s.Source);
            sb.Append(",\"lane\":").Append((int)s.Lane);
            sb.Append(",\"familyBranch\":").Append(s.FamilyBranch);
            sb.Append(",\"family\":").Append((int)s.Family);
            sb.Append(",\"forgedBy\":"); AppendJsonString(sb, s.ForgedBy ?? "");
            sb.Append('}');
        }

        public static string SerializeSingleSwordJson(Sword s)
        {
            if (s == null) return "";
            var sb = new StringBuilder(512);
            AppendSwordJson(sb, s, CultureInfo.InvariantCulture);
            return sb.ToString();
        }

        public static Sword DeserializeSingleSwordJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                if (MiniJson.Parse(json) is Dictionary<string, object> dict)
                {
                    return ParseSwordJson(dict, hasSaveVersion: true);
                }
            }
            catch { }
            return null;
        }

        public Sword RemoveSwordById(int swordId)
        {
            if (State == null || State.Swords == null) return null;
            for (int i = 0; i < State.Swords.Count; i++)
            {
                Sword sw = State.Swords[i];
                if (sw != null && sw.Id == swordId)
                {
                    State.Swords.RemoveAt(i);
                    if (State.Frenzy != null && State.Frenzy.Active && State.Frenzy.SwordId == swordId)
                    {
                        State.Frenzy.Active = false;
                        State.Frenzy.TimeLeft = 0f;
                    }
                    if (State.SelectedSwordId == swordId)
                    {
                        State.SelectedSwordId = State.Swords.Count > 0 ? State.Swords[0].Id : 0;
                    }
                    return sw;
                }
            }
            return null;
        }

        public Sword AddExternalSword(Sword incoming)
        {
            if (State == null || incoming == null) return null;
            Sword copy = incoming.Clone();
            copy.Id = State.NextSwordId++;
            copy.OnAltar = false;
            LockFamilyIfReady(copy);
            long curVal = GetSwordValue(copy);
            if (curVal > copy.PeakValue) copy.PeakValue = curVal;
            if (State.Swords == null) State.Swords = new List<Sword>();
            State.Swords.Add(copy);
            State.SelectedSwordId = copy.Id;
            return copy;
        }

        private static Sword ParseSwordJson(Dictionary<string, object> d, bool hasSaveVersion = true)
        {
            int level = GetInt(d, "level", 0);
            int storedGreatLevels = d.ContainsKey("storedGreatLevels")
                ? GetInt(d, "storedGreatLevels", 0)
                : (GetBool(d, "painBuff", false) ? 1 : 0);

            var sw = new Sword
            {
                Id = GetInt(d, "id", 1),
                Level = level,
                PeakLevel = GetInt(d, "peakLevel", level),
                BaseValue = GetInt(d, "baseValue", ForgeData.BaseSwordValue),
                FlatBonusValue = GetDouble(d, "flatBonusValue", 0.0),
                GreatMult = GetDouble(d, "greatMult", 1.0),
                ValueMult = GetDouble(d, "valueMult", 1.0),
                Strikes = GetInt(d, "strikes", 0),
                Preheated = GetBool(d, "preheated", false),
                PreheatLeft = GetInt(d, "preheatLeft", 0),
                FrenzyPips = GetInt(d, "frenzyPips", 0),
                DamageStacks = GetInt(d, "damageStacks", 0),
                StoredGreatLevels = storedGreatLevels,
                ConsecutiveSuccesses = GetInt(d, "consecutiveSuccesses", 0),
                PhoenixAshUsed = GetBool(d, "phoenixAshUsed", false),
                UnyieldingUsed = GetBool(d, "unyieldingUsed", false),
                HungryMolarBuff = GetBool(d, "hungryMolarBuff", false),
                BlindDieGreatBoost = GetBool(d, "blindDieGreatBoost", false),
                ClosedThirdEyeBoost = GetBool(d, "closedThirdEyeBoost", false),
                HeavyPaperweightBoost = GetBool(d, "heavyPaperweightBoost", false),
                ScorchedStacks = GetInt(d, "scorchedStacks", 0),
                ConsecutiveGreats = GetInt(d, "consecutiveGreats", 0),
                ConsecutiveHolds = GetInt(d, "consecutiveHolds", 0),
                ConsecutiveSame = GetInt(d, "consecutiveSame", 0),
                LastOutcome = (StrikeOutcome)GetInt(d, "lastOutcome", (int)StrikeOutcome.Maintain),
                LittleWindBellStored = GetInt(d, "littleWindBellStored", 0),
                SealingStoneHoldCount = GetInt(d, "sealingStoneHoldCount", 0),
                BronzeCogSuccesses = GetInt(d, "bronzeCogSuccesses", 0),
                CeaselessSuccesses = GetInt(d, "ceaselessSuccesses", 0),
                EternalSeedHolds = GetInt(d, "eternalSeedHolds", 0),
                EternalSeedShields = GetInt(d, "eternalSeedShields", 0),
                FirstStrikeDone = GetBool(d, "firstStrikeDone", false),
                BoundIdolTriggered = GetBool(d, "boundIdolTriggered", false),
                DopamineStacks = GetInt(d, "dopamineStacks", 0),
                DawnInheritBreakLevels = GetInt(d, "dawnInheritBreakLevels", 0),
                BoundIdolMask = GetInt(d, "boundIdolMask", 0),
                StrikesResolved = GetInt(d, "strikesResolved", 0),
                SkipNextEternalSeedHold = GetBool(d, "skipNextEternalSeedHold", false),
                EchoPending = GetInt(d, "echoPending", 0),
                PeakValue = GetLong(d, "peakValue", ForgeData.BaseSwordValue),
                OnAltar = GetBool(d, "onAltar", false),
                Inherited = GetBool(d, "inherited", false),
                Source = (SwordSource)GetInt(d, "source", (int)SwordSource.Delivered),
                Lane = (DeliveryLane)GetInt(d, "lane", (int)DeliveryLane.CitadelHoly),
                FamilyBranch = GetInt(d, "familyBranch", 0),
                Family = (SwordFamily)GetInt(d, "family", (int)SwordFamily.Basic),
                ForgedBy = GetString(d, "forgedBy", "")
            };

            // PR #9 save migration: unversioned save that serialized valueMult (Merchant swords had duplicate 2x ValueMult).
            // - a88a76b saves (neither saveVersion nor valueMult) have their doubled PeakValue corrected in LoadFromJson
            //   against theoretical peak value (with loaded relics) so already-single-2x peaks are never under-halved.
            // - PR #9 saves (no saveVersion, HAS valueMult) halve ValueMult and PeakValue unconditionally.
            // - Versioned saves (saveVersion >= 2) already use single-2x -> load as-is.
            if (!hasSaveVersion && d.ContainsKey("valueMult") && sw.Source == SwordSource.Merchant)
            {
                sw.ValueMult *= 0.5;
                if (sw.PeakValue > 0)
                {
                    sw.PeakValue = Math.Max(1L, (long)Math.Round(sw.PeakValue * 0.5, MidpointRounding.AwayFromZero));
                }
            }
            return sw;
        }

        private static void AppendFrenzyJson(StringBuilder sb, FrenzyState f, CultureInfo ic)
        {
            if (f == null) f = new FrenzyState();
            sb.Append('{');
            sb.Append("\"active\":").Append(f.Active ? "true" : "false");
            sb.Append(",\"swordId\":").Append(f.SwordId);
            sb.Append(",\"timeLeft\":"); AppendFloat(sb, f.TimeLeft, ic);
            sb.Append(",\"duration\":"); AppendFloat(sb, f.Duration, ic);
            sb.Append(",\"tookDamage\":").Append(f.TookDamage ? "true" : "false");
            sb.Append(",\"strikesInFrenzy\":").Append(f.StrikesInFrenzy);
            sb.Append('}');
        }

        private static FrenzyState ParseFrenzyJson(Dictionary<string, object> d)
        {
            return new FrenzyState
            {
                Active = GetBool(d, "active", false),
                SwordId = GetInt(d, "swordId", 0),
                TimeLeft = (float)GetDouble(d, "timeLeft", 0.0),
                Duration = (float)GetDouble(d, "duration", 0.0),
                TookDamage = GetBool(d, "tookDamage", false),
                StrikesInFrenzy = GetInt(d, "strikesInFrenzy", 0)
            };
        }

        private static void AppendPendingShatterJson(StringBuilder sb, PendingShatterState ps)
        {
            sb.Append('{');
            sb.Append("\"swordId\":").Append(ps.SwordId);
            sb.Append(",\"level\":").Append(ps.Level);
            sb.Append(",\"peakValue\":").Append(ps.PeakValue);
            sb.Append(",\"inFrenzy\":").Append(ps.InFrenzy ? "true" : "false");
            sb.Append('}');
        }

        private static PendingShatterState ParsePendingShatterJson(Dictionary<string, object> d)
        {
            return new PendingShatterState
            {
                SwordId = GetInt(d, "swordId", 0),
                Level = GetInt(d, "level", 0),
                PeakValue = GetLong(d, "peakValue", 0),
                InFrenzy = GetBool(d, "inFrenzy", false)
            };
        }

        private static void AppendStrikeSnapshotJson(StringBuilder sb, StrikeSnapshot snap, CultureInfo ic)
        {
            sb.Append('{');
            sb.Append("\"swords\":[");
            if (snap.Swords != null)
            {
                for (int i = 0; i < snap.Swords.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    AppendSwordJson(sb, snap.Swords[i], ic);
                }
            }
            sb.Append(']');
            sb.Append(",\"selectedSwordId\":").Append(snap.SelectedSwordId);
            sb.Append(",\"gold\":").Append(snap.Gold);
            sb.Append(",\"chaliceTributeToday\":").Append(snap.ChaliceTributeToday);
            sb.Append(",\"giantSpineCharge\":").Append(snap.GiantSpineCharge);
            sb.Append(",\"giantSpineShields\":").Append(snap.GiantSpineShields);
            sb.Append(",\"wireSheathUsedToday\":").Append(snap.WireSheathUsedToday ? "true" : "false");
            sb.Append(",\"twinCountToday\":").Append(snap.TwinCountToday);
            sb.Append(",\"pendingInheritLevel\":").Append(snap.PendingInheritLevel);
            sb.Append(",\"pendingInheritPips\":").Append(snap.PendingInheritPips);
            sb.Append(",\"pendingDawnBreakLevels\":").Append(snap.PendingDawnBreakLevels);
            sb.Append(",\"pendingHungryMolar\":").Append(snap.PendingHungryMolar ? "true" : "false");
            sb.Append(",\"frenzy\":");
            AppendFrenzyJson(sb, snap.Frenzy, ic);
            sb.Append('}');
        }

        private static StrikeSnapshot ParseStrikeSnapshotJson(Dictionary<string, object> d, bool hasSaveVersion = true)
        {
            var snap = new StrikeSnapshot
            {
                SelectedSwordId = GetInt(d, "selectedSwordId", 0),
                Gold = GetLong(d, "gold", 0),
                ChaliceTributeToday = GetLong(d, "chaliceTributeToday", 0),
                GiantSpineCharge = GetInt(d, "giantSpineCharge", 0),
                GiantSpineShields = GetInt(d, "giantSpineShields", 0),
                WireSheathUsedToday = GetBool(d, "wireSheathUsedToday", false),
                TwinCountToday = GetInt(d, "twinCountToday", 0),
                PendingInheritLevel = GetInt(d, "pendingInheritLevel", 0),
                PendingInheritPips = GetInt(d, "pendingInheritPips", 0),
                PendingDawnBreakLevels = GetInt(d, "pendingDawnBreakLevels", 0),
                PendingHungryMolar = GetBool(d, "pendingHungryMolar", false)
            };
            if (d.TryGetValue("swords", out var swObj) && swObj is List<object> swList)
            {
                foreach (var o in swList)
                {
                    if (o is Dictionary<string, object> sd) snap.Swords.Add(ParseSwordJson(sd, hasSaveVersion));
                }
            }
            if (d.TryGetValue("frenzy", out var fObj) && fObj is Dictionary<string, object> fDict)
            {
                snap.Frenzy = ParseFrenzyJson(fDict);
            }
            return snap;
        }

        private static void AppendRunStatsJson(StringBuilder sb, RunStats st)
        {
            if (st == null) st = new RunStats();
            sb.Append('{');
            sb.Append("\"totalStrikes\":").Append(st.TotalStrikes);
            sb.Append(",\"totalGreat\":").Append(st.TotalGreat);
            sb.Append(",\"totalShatters\":").Append(st.TotalShatters);
            sb.Append(",\"maxSwordLevel\":").Append(st.MaxSwordLevel);
            sb.Append(",\"maxSwordValue\":").Append(st.MaxSwordValue);
            sb.Append(",\"tributesMet\":").Append(st.TributesMet);
            sb.Append(",\"frenziesEntered\":").Append(st.FrenziesEntered);
            sb.Append(",\"endlessTributesMet\":").Append(st.EndlessTributesMet);
            sb.Append('}');
        }

        private static void AppendStringList(StringBuilder sb, List<string> list)
        {
            sb.Append('[');
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    AppendJsonString(sb, list[i]);
                }
            }
            sb.Append(']');
        }

        private static void AppendStringIntDict(StringBuilder sb, Dictionary<string, int> dict)
        {
            sb.Append('{');
            if (dict != null)
            {
                bool first = true;
                foreach (var kv in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    AppendJsonString(sb, kv.Key);
                    sb.Append(':').Append(kv.Value);
                }
            }
            sb.Append('}');
        }

        private static void AppendDouble(StringBuilder sb, double v, CultureInfo ic)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) sb.Append('0');
            else sb.Append(v.ToString("G17", ic));
        }

        private static void AppendFloat(StringBuilder sb, float v, CultureInfo ic)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) sb.Append('0');
            else sb.Append(v.ToString("G9", ic));
        }

        public bool LoadFromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                var root = MiniJson.Parse(json) as Dictionary<string, object>;
                if (root == null) return false;
                bool hasSaveVersion = root.ContainsKey("saveVersion");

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
                    AdRerollUsedToday = GetBool(root, "adRerollUsedToday", false),
                    AdRescueUsedToday = GetBool(root, "adRescueUsedToday", false),
                    AdRageForgiveUsedInRun = GetBool(root, "adRageForgiveUsedInRun", false),
                    ChaliceTributeToday = GetLong(root, "chaliceTributeToday", 0),
                    GiantSpineCharge = GetInt(root, "giantSpineCharge", 0),
                    GiantSpineShields = GetInt(root, "giantSpineShields", 0),
                    WireSheathUsedToday = GetBool(root, "wireSheathUsedToday", false),
                    TwinCountToday = GetInt(root, "twinCountToday", 0),
                    WornVoucherRerollsLeft = GetInt(root, "wornVoucherRerollsLeft", 0),
                    CollectorsHookUsedToday = GetInt(root, "collectorsHookUsedToday", 0),
                    ExtraSwordsTomorrow = GetInt(root, "extraSwordsTomorrow", 0),
                    UndertakerLedgerExtra = GetInt(root, "undertakerLedgerExtra", 0),
                    DragonsPardonUsed = GetBool(root, "dragonsPardonUsed", false),
                    OssuaryTicketDamage = GetInt(root, "ossuaryTicketDamage", 0),
                    OssuaryTicketMaintain = GetInt(root, "ossuaryTicketMaintain", 0),
                    OssuaryTicketSuccess = GetInt(root, "ossuaryTicketSuccess", 0),
                    OssuaryTicketGreat = GetInt(root, "ossuaryTicketGreat", 0),
                    FateKnifeRemoved = GetInt(root, "fateKnifeRemoved", 0),
                    MerchantExtraOffers = GetInt(root, "merchantExtraOffers", 0),
                    ExtraRelicSlots = GetInt(root, "extraRelicSlots", 0),
                    GhostTicketBoughtThisVisit = GetBool(root, "ghostTicketBought", false),
                    RoyalChangeCredit = GetDouble(root, "royalChangeCredit", 0.0),
                    TaxTallyCredits = GetInt(root, "taxTallyCredits", 0),
                    ChrysalisDaysLeft = GetInt(root, "chrysalisDaysLeft", 0),
                    TwoFacedAltarBreak = GetBool(root, "twoFacedAltarBreak", false),
                    PendingTwoFacedForce = GetBool(root, "pendingTwoFacedForce", false),
                    CrystalBallCharges = GetInt(root, "crystalBallCharges", 0),
                    CrystalBallReveal = GetInt(root, "crystalBallReveal", -1),
                    CrystalBallSwordId = GetInt(root, "crystalBallSwordId", 0),
                    SplitTwinMirrorCount = GetInt(root, "splitTwinMirrorCount", 0),
                    LastRelicValueBonus = GetDouble(root, "lastRelicValueBonus", 0.0),
                    SmithWillLeft = GetInt(root, "smithWillLeft", 2),
                    PendingInheritLevel = GetInt(root, "pendingInheritLevel", 0),
                    PendingInheritPips = GetInt(root, "pendingInheritPips", 0),
                    PendingDawnBreakLevels = GetInt(root, "pendingDawnBreakLevels", 0),
                    PendingHungryMolar = GetBool(root, "pendingHungryMolar", false),
                    TwinMoldUsedToday = GetBool(root, "twinMoldUsedToday", false),
                    MirrorAnvilUsedRun = GetBool(root, "mirrorAnvilUsedRun", false),
                    DragonDefeated = GetBool(root, "dragonDefeated", false),
                    EndlessMode = GetBool(root, "endlessMode", false),
                    GameOver = GetBool(root, "gameOver", false)
                };

                if (root.TryGetValue("crystalBallSig", out var cbsObj) && cbsObj is string cbs)
                    s.CrystalBallSig = string.IsNullOrEmpty(cbs) ? null : cbs;

                if (root.TryGetValue("calendarStartDate", out var csdObj) && csdObj is string csd && !string.IsNullOrEmpty(csd))
                {
                    s.CalendarStartDate = csd;
                }
                else
                {
                    int offsetDays = Math.Max(0, s.Day - 1);
                    s.CalendarStartDate = DateTime.Now.Date.AddDays(-offsetDays).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                }

                if (root.TryGetValue("relics", out var rObj) && rObj is List<object> rList)
                {
                    foreach (var o in rList) if (o is string id) s.Relics.Add(id);
                }
                if (root.TryGetValue("starterRelics", out var stObj) && stObj is List<object> stList)
                {
                    foreach (var o in stList) if (o is string id) s.StarterRelicChoices.Add(id);
                    SanitizeStarterRelicChoices(s);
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
                                Bought = GetBool(d, "bought", false),
                                DisplayedFateOutcome = GetInt(d, "fate", 0)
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
                            s.Swords.Add(ParseSwordJson(d, hasSaveVersion));
                        }
                    }
                }
                if (root.TryGetValue("items", out var itObj) && itObj is Dictionary<string, object> itDict)
                {
                    foreach (var kv in itDict) s.Items[kv.Key] = Convert.ToInt32(kv.Value, CultureInfo.InvariantCulture);
                }

                if (root.TryGetValue("stats", out var statsObj) && statsObj is Dictionary<string, object> stDict)
                {
                    s.Stats.TotalStrikes = GetInt(stDict, "totalStrikes", 0);
                    s.Stats.TotalGreat = GetInt(stDict, "totalGreat", 0);
                    s.Stats.TotalShatters = GetInt(stDict, "totalShatters", 0);
                    s.Stats.MaxSwordLevel = GetInt(stDict, "maxSwordLevel", 0);
                    s.Stats.MaxSwordValue = GetLong(stDict, "maxSwordValue", 0);
                    s.Stats.TributesMet = GetInt(stDict, "tributesMet", 0);
                    s.Stats.FrenziesEntered = GetInt(stDict, "frenziesEntered", GetInt(root, "frenziesEntered", 0));
                    s.Stats.EndlessTributesMet = GetInt(stDict, "endlessTributesMet", GetInt(root, "endlessTributesMet", 0));
                }
                else
                {
                    s.Stats.FrenziesEntered = GetInt(root, "frenziesEntered", 0);
                    s.Stats.EndlessTributesMet = GetInt(root, "endlessTributesMet", 0);
                }

                if (root.TryGetValue("frenzy", out var frObj) && frObj is Dictionary<string, object> frDict)
                {
                    s.Frenzy = ParseFrenzyJson(frDict);
                }

                s.GhostMerchant.Active = GetBool(root, "ghostActive", false);
                s.GhostMerchant.DisplaySlots = GetInt(root, "ghostDisplaySlots", 4);
                if (root.TryGetValue("ghostStock", out var gsObj) && gsObj is Dictionary<string, object> gsDict)
                {
                    foreach (var kv in gsDict) s.GhostMerchant.Stock[kv.Key] = Convert.ToInt32(kv.Value, CultureInfo.InvariantCulture);
                }
                if (root.TryGetValue("ghostOffers", out var goObj) && goObj is List<object> goList)
                {
                    foreach (var o in goList) if (o is string oid) s.GhostMerchant.Offers.Add(oid);
                }
                else if (s.GhostMerchant.Active && s.GhostMerchant.Stock.Count > 0 && s.GhostMerchant.Offers.Count == 0)
                {
                    foreach (var kv in s.GhostMerchant.Stock) s.GhostMerchant.Offers.Add(kv.Key);
                }
                if (s.ShopSeenToday == null) s.ShopSeenToday = new Dictionary<string, int>();
                s.ShopSeenToday.Clear();
                if (root.TryGetValue("shopSeenToday", out var ssObj) && ssObj is Dictionary<string, object> ssDict)
                {
                    foreach (var kv in ssDict) s.ShopSeenToday[kv.Key] = Convert.ToInt32(kv.Value, CultureInfo.InvariantCulture);
                }
                if (root.TryGetValue("unlockedRelics", out var urObj) && urObj is List<object> urList)
                {
                    foreach (var o in urList)
                    {
                        if (o is string uid && !string.IsNullOrEmpty(uid))
                        {
                            _metaUnlockedRelics.Add(uid);
                            if (!s.UnlockedRelics.Contains(uid)) s.UnlockedRelics.Add(uid);
                        }
                    }
                }
                foreach (var mid in _metaUnlockedRelics)
                {
                    if (!s.UnlockedRelics.Contains(mid)) s.UnlockedRelics.Add(mid);
                }
                if (root.TryGetValue("boss", out var bossObj) && bossObj is Dictionary<string, object> bDict)
                {
                    s.Boss.Active = GetBool(bDict, "active", false);
                    s.Boss.Victory = GetBool(bDict, "victory", false);
                    s.Boss.Defeat = GetBool(bDict, "defeat", false);
                    s.Boss.Hp = GetInt(bDict, "hp", 0);
                    s.Boss.MaxHp = GetInt(bDict, "maxHp", ForgeData.DragonBossMaxHp);
                    s.Boss.PlayerHp = GetInt(bDict, "playerHp", 0);
                    s.Boss.PlayerMaxHp = GetInt(bDict, "playerMaxHp", ForgeData.PlayerBossMaxHp);
                    s.Boss.Shield = GetInt(bDict, "shield", 0);
                    s.Boss.DragonAtkTimer = (float)GetDouble(bDict, "dragonAtkTimer", 0);
                    s.Boss.TimeLeft = (float)GetDouble(bDict, "timeLeft", 0);
                    s.Boss.SwordId = GetInt(bDict, "swordId", 0);
                    s.Boss.UltCooldown = (float)GetDouble(bDict, "ultCooldown", 0);
                    s.Boss.Slashes = GetInt(bDict, "slashes", 0);
                    s.Boss.TotalDamage = GetInt(bDict, "totalDamage", 0);
                }
                if (root.TryGetValue("pendingShatter", out var psObj) && psObj is Dictionary<string, object> psDict)
                {
                    s.PendingShatter = ParsePendingShatterJson(psDict);
                }
                if (root.TryGetValue("prevStrikeSnapshot", out var snapObj) && snapObj is Dictionary<string, object> snapDict)
                {
                    s.PrevStrikeSnapshot = ParseStrikeSnapshotJson(snapDict, hasSaveVersion);
                }

                // Legacy save migration (!hasSaveVersion): also migrate PendingShatter.PeakValue and Stats.MaxSwordValue
                // when they reflect a doubled Merchant sword peak.
                if (!hasSaveVersion)
                {
                    bool hadMerchantSword = false;
                    long maxPreMigrationMerchantPeak = 0;
                    long maxPostMigrationNonMerchantPeak = 0;
                    long maxPostMigrationAnyPeak = 0;

                    bool hasIronSignet = s.Relics != null && s.Relics.Contains("iron_signet");
                    bool hasDragonSignet = s.Relics != null && s.Relics.Contains("dragon_signet");
                    long ComputeTheoreticalPeak(Sword psw)
                    {
                        int pkLv = Math.Max(psw.Level, psw.PeakLevel);
                        double gMult = psw.GreatMult <= 0 ? 1.0 : psw.GreatMult;
                        double vMult = psw.ValueMult <= 0 ? 1.0 : psw.ValueMult;
                        double baseVal = psw.BaseValue * Math.Pow(ForgeData.BaseValueMult, pkLv) + psw.FlatBonusValue;
                        double v = baseVal * gMult * vMult;
                        if (hasIronSignet) v *= 1.25;
                        if (hasDragonSignet && pkLv >= 12) v *= 1.5;
                        return Math.Max(1L, (long)Math.Round(v, MidpointRounding.AwayFromZero));
                    }

                    void InspectRawSwordList(List<object> rawList, List<Sword> parsedList)
                    {
                        if (rawList == null || parsedList == null) return;
                        int count = Math.Min(rawList.Count, parsedList.Count);
                        for (int idx = 0; idx < count; idx++)
                        {
                            Sword psw = parsedList[idx];
                            if (psw == null) continue;
                            if (psw.Source == SwordSource.Merchant)
                            {
                                hadMerchantSword = true;
                                if (rawList[idx] is Dictionary<string, object> rawDict)
                                {
                                    long rawPeak = GetLong(rawDict, "peakValue", 0);
                                    if (rawPeak > maxPreMigrationMerchantPeak) maxPreMigrationMerchantPeak = rawPeak;
                                    // a88a76b-era save (no saveVersion AND no valueMult key):
                                    // ValueMult defaulted to 1.0, but PeakValue was serialized with duplicate 2x.
                                    // Halve PeakValue when it exceeds the sword's theoretical peak at PeakLevel.
                                    if (!rawDict.ContainsKey("valueMult") && psw.PeakValue > 0)
                                    {
                                        long theoPeak = ComputeTheoreticalPeak(psw);
                                        if (psw.PeakValue > theoPeak)
                                        {
                                            long halved = Math.Max(1L, (long)Math.Round(psw.PeakValue * 0.5, MidpointRounding.AwayFromZero));
                                            psw.PeakValue = Math.Max(1L, Math.Min(halved, theoPeak));
                                        }
                                    }
                                }
                            }
                            else
                            {
                                if (psw.PeakValue > maxPostMigrationNonMerchantPeak) maxPostMigrationNonMerchantPeak = psw.PeakValue;
                            }
                            if (psw.PeakValue > maxPostMigrationAnyPeak) maxPostMigrationAnyPeak = psw.PeakValue;
                        }
                    }

                    if (root.TryGetValue("swords", out var rawSwObj) && rawSwObj is List<object> rawSwList)
                    {
                        InspectRawSwordList(rawSwList, s.Swords);
                    }
                    if (s.PrevStrikeSnapshot != null
                        && root.TryGetValue("prevStrikeSnapshot", out var rawSnapObj)
                        && rawSnapObj is Dictionary<string, object> rawSnapDict
                        && rawSnapDict.TryGetValue("swords", out var rawSnapSwObj)
                        && rawSnapSwObj is List<object> rawSnapSwList)
                    {
                        InspectRawSwordList(rawSnapSwList, s.PrevStrikeSnapshot.Swords);
                    }

                    if (s.PendingShatter != null && s.PendingShatter.PeakValue > 0)
                    {
                        bool pendingIsMerchant = false;
                        for (int i = 0; i < s.Swords.Count; i++)
                        {
                            if (s.Swords[i].Id == s.PendingShatter.SwordId && s.Swords[i].Source == SwordSource.Merchant)
                            {
                                pendingIsMerchant = true;
                                break;
                            }
                        }
                        if (!pendingIsMerchant && s.PrevStrikeSnapshot != null && s.PrevStrikeSnapshot.Swords != null)
                        {
                            for (int i = 0; i < s.PrevStrikeSnapshot.Swords.Count; i++)
                            {
                                if (s.PrevStrikeSnapshot.Swords[i].Id == s.PendingShatter.SwordId
                                    && s.PrevStrikeSnapshot.Swords[i].Source == SwordSource.Merchant)
                                {
                                    pendingIsMerchant = true;
                                    break;
                                }
                            }
                        }
                        if (pendingIsMerchant)
                        {
                            hadMerchantSword = true;
                            if (s.PendingShatter.PeakValue > maxPreMigrationMerchantPeak)
                                maxPreMigrationMerchantPeak = s.PendingShatter.PeakValue;
                            s.PendingShatter.PeakValue = Math.Max(1L, (long)Math.Round(s.PendingShatter.PeakValue * 0.5, MidpointRounding.AwayFromZero));
                            if (s.PendingShatter.PeakValue > maxPostMigrationAnyPeak)
                                maxPostMigrationAnyPeak = s.PendingShatter.PeakValue;
                        }
                    }

                    if (hadMerchantSword
                        && s.Stats.MaxSwordValue > 0
                        && s.Stats.MaxSwordValue > maxPostMigrationNonMerchantPeak
                        && s.Stats.MaxSwordValue <= maxPreMigrationMerchantPeak)
                    {
                        long halvedMax = Math.Max(1L, (long)Math.Round(s.Stats.MaxSwordValue * 0.5, MidpointRounding.AwayFromZero));
                        s.Stats.MaxSwordValue = Math.Max(maxPostMigrationAnyPeak, halvedMax);
                    }
                }

                // Saved stock must obey the same unlock days as newly generated offers.
                // Preserve items the player has already purchased.
                if (s.GhostMerchant != null)
                {
                    var savedOffers = s.GhostMerchant.Offers;
                    if (savedOffers != null)
                    {
                        savedOffers.RemoveAll(id =>
                        {
                            GhostItemDef savedDef = ForgeData.GetGhostItem(id);
                            return savedDef != null && !ForgeData.IsGhostItemUnlocked(id, s.Day);
                        });
                    }
                    var savedStock = s.GhostMerchant.Stock;
                    if (savedStock != null)
                    {
                        var locked = new List<string>();
                        foreach (var kv in savedStock)
                        {
                            GhostItemDef savedDef = ForgeData.GetGhostItem(kv.Key);
                            if (savedDef != null && !ForgeData.IsGhostItemUnlocked(kv.Key, s.Day))
                                locked.Add(kv.Key);
                        }
                        for (int i = 0; i < locked.Count; i++) savedStock.Remove(locked[i]);
                    }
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
                    else if (c == '\b') sb.Append("\\b");
                    else if (c == '\f') sb.Append("\\f");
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

        private static string GetString(Dictionary<string, object> d, string k, string fallback) =>
            d.TryGetValue(k, out var v) && v is string s ? s : fallback;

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
                        else if (n == 'b') sb.Append('\b');
                        else if (n == 'f') sb.Append('\f');
                        else if (n == 'u' && i + 4 <= s.Length)
                        {
                            string hex = s.Substring(i, 4);
                            if (ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort code))
                            {
                                sb.Append((char)code);
                                i += 4;
                            }
                        }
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
