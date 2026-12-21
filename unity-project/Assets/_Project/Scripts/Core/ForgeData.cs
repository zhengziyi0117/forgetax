using System;
using System.Collections.Generic;

namespace ForgeTax.Core
{
    /// <summary>
    /// 1:1 Verified ForgeTax (铸剑纳贡) numerical tables, all 24 original relics (+ 2 duplication relics),
    /// Ghost Merchant items, and Day-24 Dragon Boss constants.
    /// Digit-for-digit match with docs/forgetax_data.md.
    /// </summary>
    public static class ForgeData
    {
        public const int BaseSwordValue = 320;
        public const double BaseValueMult = 1.5;
        public const double GreatSuccessMult = 2.5;
        public const int MaxRelicSlots = 8;
        public const int MaxDragonRage = 3;
        public const int ContractDays = 24;
        public const int BaseFrenzyPips = 10;
        public const float BaseFrenzyDuration = 4.0f;
        public const int BasePreheatStrikes = 3;
        public const int DailyMorningSwords = 3;
        public const int DragonBossMaxHp = 4000;
        public const int PlayerBossMaxHp = 1000;
        public const int GlassHourglassGreatLevels = 3; // Configurable: 3 per relic list (5 per frenzy guide)
        public const string WeChatAppId = "wx8e52128359dceac9";
        public const string GameTitle = "铁匠造剑铺";

        /// <summary>
        /// Exact 31-row 1000-ticket probability table (+0 to +30). Every row sums to 1000.
        /// Base non-destroy deck ratio is 3:5:11:2 (21 tickets).
        /// </summary>
        public static readonly TicketRow[] BaseTicketTable = new TicketRow[]
        {
            new TicketRow(0,   143, 238, 524, 95), // +0  (0.0%)
            new TicketRow(18,  140, 234, 514, 94), // +1  (1.8%)
            new TicketRow(59,  134, 224, 493, 90), // +2  (5.9%)
            new TicketRow(129, 125, 207, 456, 83), // +3  (12.9%)
            new TicketRow(248, 107, 179, 394, 72), // +4  (24.8%)
            new TicketRow(297, 101, 167, 368, 67), // +5  (29.7%)
            new TicketRow(347, 93,  156, 342, 62), // +6  (34.7%)
            new TicketRow(383, 88,  147, 323, 59), // +7  (38.3%)
            new TicketRow(418, 83,  139, 305, 55), // +8  (41.8%)
            new TicketRow(443, 79,  133, 292, 53), // +9  (44.3%)
            new TicketRow(467, 76,  127, 279, 51), // +10 (46.7%)
            new TicketRow(491, 73,  121, 267, 48), // +11 (49.1%)
            new TicketRow(505, 71,  118, 259, 47), // +12 (50.5%)
            new TicketRow(519, 69,  114, 252, 46), // +13 (51.9%)
            new TicketRow(532, 67,  111, 245, 45), // +14 (53.2%)
            new TicketRow(545, 65,  109, 238, 43), // +15 (54.5%)
            new TicketRow(558, 63,  105, 232, 42), // +16 (55.8%)
            new TicketRow(576, 61,  101, 222, 40), // +17 (57.6%)
            new TicketRow(594, 58,  97,  213, 38), // +18 (59.4%)
            new TicketRow(612, 56,  92,  203, 37), // +19 (61.2%)
            new TicketRow(630, 53,  88,  194, 35), // +20 (63.0%)
            new TicketRow(639, 52,  86,  189, 34), // +21 (63.9%)
            new TicketRow(648, 50,  84,  184, 34), // +22 (64.8%)
            new TicketRow(657, 49,  82,  179, 33), // +23 (65.7%)
            new TicketRow(666, 48,  79,  175, 32), // +24 (66.6%)
            new TicketRow(675, 47,  77,  170, 31), // +25 (67.5%)
            new TicketRow(684, 45,  75,  166, 30), // +26 (68.4%)
            new TicketRow(693, 44,  73,  161, 29), // +27 (69.3%)
            new TicketRow(702, 43,  71,  156, 28), // +28 (70.2%)
            new TicketRow(711, 41,  69,  151, 28), // +29 (71.1%)
            new TicketRow(720, 40,  67,  147, 26)  // +30 (72.0%)
        };

        /// <summary>Zero-shatter tickets used during Preheat and Frenzy (3:5:11:2 ratio).</summary>
        public static readonly TicketRow ZeroShatterTickets = new TicketRow(0, 143, 238, 524, 95);

        /// <summary>Verified 24-day Dragon Tribute targets (Day 1 = 1,800 -> Day 24 = 4,000,000).</summary>
        public static readonly long[] DailyTributes = new long[]
        {
            1800,    // Day 1
            2100,    // Day 2
            2600,    // Day 3 (Ghost Merchant)
            3400,    // Day 4
            4600,    // Day 5
            6400,    // Day 6 (Ghost Merchant)
            9200,    // Day 7
            13200,   // Day 8
            24000,   // Day 9 (Ghost Merchant)
            39000,   // Day 10
            64000,   // Day 11
            98000,   // Day 12 (Ghost Merchant)
            148000,  // Day 13
            215000,  // Day 14
            300000,  // Day 15 (Ghost Merchant)
            400000,  // Day 16
            550000,  // Day 17
            750000,  // Day 18 (Ghost Merchant)
            1000000, // Day 19
            1300000, // Day 20
            1700000, // Day 21 (Ghost Merchant)
            2250000, // Day 22
            3000000, // Day 23
            4000000  // Day 24 (Ghost Merchant + Dragon Boss Finale)
        };

        /// <summary>
        /// All 24 original Steam ForgeTax relics (exact IDs, official Simplified Chinese names,
        /// rarities, sword-coin costs &amp; unlock days) + 2 duplication relics (26 total).
        /// </summary>
        public static readonly RelicDef[] Relics = new RelicDef[]
        {
            // --- 损伤流 (Damage Archetype) ---
            new RelicDef("patched_apron", "补过的围裙", RelicArchetype.Damage, RelicRarity.Common, 1, 2, true, "裙",
                "损伤剑值+300G", "每次损伤：剑值固定 +300 G。"),
            new RelicDef("cracked_splice", "开裂的接合片", RelicArchetype.Damage, RelicRarity.Rare, 2, 2, true, "裂",
                "损伤叠减破坏率", "每次损伤使本剑破坏率相对 -15%，最多叠加 4 层（-60%）。"),
            new RelicDef("unbroken_oath", "不屈誓言", RelicArchetype.Damage, RelicRarity.Rare, 2, 2, true, "誓",
                "损伤70%+1级", "每次损伤有 70% 概率反而 +1 级（不掉级）。"),
            new RelicDef("cracked_crown", "裂冠", RelicArchetype.Damage, RelicRarity.Rare, 1, 2, true, "冠",
                "掉级返50%价值", "损伤掉级时，把损失等级对应价值的 50% 作为固定加值返还到剑上（+0 无效）。"),
            new RelicDef("defeated_kings_seal", "败王玉玺", RelicArchetype.Damage, RelicRarity.Rare, 2, 8, true, "玺",
                "损伤蓄大成功级", "每次损伤为下一次大成功储存 +1 级（无上限）；存满 ≥10 级时该剑大成功签 +4，大成功后清空。"),
            new RelicDef("abyssal_pearl", "深海之珠", RelicArchetype.Damage, RelicRarity.Legendary, 4, 8, true, "珠",
                "损伤签+4成功-4", "基础牌组改造：损伤签 +4，成功签 -4（3→7 / 11→7）。"),

            // --- 保碎流 (Shield Archetype) ---
            new RelicDef("black_knot", "黑色绳结", RelicArchetype.Shield, RelicRarity.Common, 1, 2, true, "结",
                "破坏率-15%", "所有剑的破坏率相对 -15%。"),
            new RelicDef("iron_comb", "铁梳", RelicArchetype.Shield, RelicRarity.Common, 1, 2, true, "梳",
                "基础破坏签-1", "基础破坏签 -1（约减少 4.8% 绝对破坏率）。"),
            new RelicDef("wirebound_scabbard", "铁丝缠鞘", RelicArchetype.Shield, RelicRarity.Rare, 2, 2, true, "鞘",
                "每日首碎改损伤", "每天第一次破坏改为损伤（任意剑），每天重置。"),
            new RelicDef("phoenix_ash", "凤凰之灰", RelicArchetype.Shield, RelicRarity.Rare, 3, 2, true, "凰",
                "每剑免碎价值-30%", "每把剑一次：取消一次破坏，等级不变，剑值 -30%。"),
            new RelicDef("unyielding_cornerstone", "不倒基石", RelicArchetype.Shield, RelicRarity.Legendary, 4, 8, true, "石",
                "每剑首碎改损伤", "每把剑的第一次破坏改为损伤。"),
            new RelicDef("giants_spine", "巨人脊骨", RelicArchetype.Shield, RelicRarity.Legendary, 4, 16, true, "骨",
                "3伤存1护盾", "每累计 3 次损伤储存 1 次保护（最多存 1 次），将下次破坏改为损伤；保护触发的损伤不计充能。"),

            // --- 兜底继承流 (Fallback / Inheritance Archetype) ---
            new RelicDef("undertakers_chalice", "送葬人的圣杯", RelicArchetype.Fallback, RelicRarity.Rare, 1, 2, true, "杯",
                "碎剑返30%残值", "剑破坏时，按其历史峰值剑值的 30% 计入本日贡品；入神期间破坏则 40%。"),
            new RelicDef("broken_holy_sword", "折断的圣剑", RelicArchetype.Fallback, RelicRarity.Rare, 1, 2, true, "圣",
                "碎剑传30%级+3充能", "破坏剑等级的 30% 传给下一把从未敲过的剑，并给它 3 格入神充能；与黎明之鞘同时持有时融合为「重获黎明的圣剑」。"),
            new RelicDef("dawn_scabbard", "黎明之鞘", RelicArchetype.Fallback, RelicRarity.Legendary, 3, 8, true, "黎",
                "碎剑传40%级+4充能", "破坏剑等级的 40% 传给下一把从未敲过的剑，并给它 4 格入神充能；与折断的圣剑融合后叠加为 70% + 7 格充能。"),
            new RelicDef("hungry_molar", "饥饿臼齿", RelicArchetype.Fallback, RelicRarity.Common, 1, 2, true, "齿",
                "+4碎下剑成功+6", "+4 及以上的剑破坏时，下一把未锻造的 +0 剑终生成功签 +6。"),

            // --- 入神/大成功流 (Frenzy / Great Success Archetype) ---
            new RelicDef("double_knot", "双重绳结", RelicArchetype.Frenzy, RelicRarity.Common, 1, 2, true, "双",
                "连成偶数次x1.15", "连续第 2、4、6… 次成功/大成功：剑值 ×1.15（永久留在剑上）；维持/损伤/破坏重置计数。"),
            new RelicDef("ember_locket", "余烬吊坠", RelicArchetype.Frenzy, RelicRarity.Rare, 2, 2, true, "烬",
                "首锤+2入神充能", "每把剑第一次普通敲击额外 +2 入神充能（首锤计 3 格，8 锤即可入神）。"),
            new RelicDef("glass_hourglass", "玻璃沙漏", RelicArchetype.Frenzy, RelicRarity.Rare, 2, 2, true, "漏",
                "入神大成功+3级", "入神期间的大成功变为 +3 级（原作列表为 +3）。"),
            new RelicDef("perfect_mana_core", "完美魔力核", RelicArchetype.Frenzy, RelicRarity.Legendary, 4, 8, true, "核",
                "入神大成功签+10", "入神期间基础牌组大成功签 +10。"),
            new RelicDef("bell_collar", "铃铛项圈", RelicArchetype.Frenzy, RelicRarity.Rare, 2, 8, true, "铃",
                "入神每锤x1.05", "入神期间每敲一锤（无论结果），该剑价值 ×1.05。"),
            new RelicDef("seal_of_twins", "双生印", RelicArchetype.Frenzy, RelicRarity.Legendary, 4, 16, true, "印",
                "存活2%复制剑", "每次剑存活下来的敲击有 2% 概率完整复制这把剑。"),

            // --- 概率改造 (Deck Modification Archetype) ---
            new RelicDef("bent_nail", "弯钉", RelicArchetype.Deck, RelicRarity.Common, 1, 2, true, "弯",
                "成功签+4", "基础牌组成功签 +4。"),
            new RelicDef("golden_nail", "金钉", RelicArchetype.Deck, RelicRarity.Common, 1, 2, true, "金",
                "大成功签+2", "基础牌组大成功签 +2。"),

            // --- 微信小游戏扩展复制流 (Minigame Duplication Relics) ---
            new RelicDef("twin_mold", "双剑铸模", RelicArchetype.Duplicate, RelicRarity.Rare, 3, 2, false, "模",
                "每日复制50%等级", "【扩展】每天第一次发动时，将当前最高级剑 50% 等级（向下取整）复制给一把 +0 新剑。"),
            new RelicDef("mirror_anvil", "镜面铁砧", RelicArchetype.Duplicate, RelicRarity.Legendary, 4, 8, false, "镜",
                "每局一次完美复刻", "【扩展】每局一次：完整复制当前剑（同等级/倍率/附加值）到剑架；若满位改为获得 50% 金币。")
        };

        /// <summary>Day 1 starter relic pool (all 1-sword-coin Day-2-unlocked original relics).</summary>
        public static readonly string[] StarterPoolIds = new string[]
        {
            "patched_apron",
            "cracked_crown",
            "black_knot",
            "iron_comb",
            "undertakers_chalice",
            "broken_holy_sword",
            "hungry_molar",
            "double_knot",
            "bent_nail",
            "golden_nail"
        };

        public static readonly GhostItemDef[] GhostItems = new GhostItemDef[]
        {
            new GhostItemDef("dragon_scale", "裂开的龙鳞", "鳞", 0.30, 500, 2,
                "碎剑时抵挡1次破坏并完整保留当前剑身。"),
            new GhostItemDef("regret_clock", "悔恨的发条", "钟", 0.85, 1500, 2,
                "回溯上一锤结果（可撤回碎剑或损伤掉级）。"),
            new GhostItemDef("cool_stardust", "冷却的星屑", "尘", 0.45, 720, 2,
                "立即为当前剑充能+5格入神槽。"),
            new GhostItemDef("iron_blank", "黑铁剑胚", "胚", 0.40, 700, 2,
                "立即向剑架补充1把 +0 基础剑（可用于换遗物或锻造）。"),
            new GhostItemDef("refined_blank", "百炼剑胚", "炼", 0.90, 1600, 1,
                "立即向剑架补充1把 +3 强化剑，省去前期风险。")
        };

        private static readonly Dictionary<string, RelicDef> RelicMap;
        private static readonly Dictionary<string, GhostItemDef> GhostItemMap;

        static ForgeData()
        {
            RelicMap = new Dictionary<string, RelicDef>(Relics.Length);
            for (int i = 0; i < Relics.Length; i++)
            {
                RelicMap[Relics[i].Id] = Relics[i];
            }

            GhostItemMap = new Dictionary<string, GhostItemDef>(GhostItems.Length);
            for (int i = 0; i < GhostItems.Length; i++)
            {
                GhostItemMap[GhostItems[i].Id] = GhostItems[i];
            }
        }

        public static RelicDef GetRelic(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return RelicMap.TryGetValue(id, out var def) ? def : null;
        }

        public static GhostItemDef GetGhostItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return GhostItemMap.TryGetValue(id, out var def) ? def : null;
        }

        public static TicketRow GetBaseTickets(int level)
        {
            int lv = Math.Max(0, level);
            if (lv < BaseTicketTable.Length)
            {
                return BaseTicketTable[lv];
            }

            // Endless mode extrapolation above +30 (capped at 82% shatter)
            int shatter = Math.Min(820, 720 + (lv - 30) * 8);
            int rem = 1000 - shatter;
            int damage = (rem * 3) / 21;
            int maintain = (rem * 5) / 21;
            int success = (rem * 11) / 21;
            int great = rem - damage - maintain - success;
            return new TicketRow(shatter, damage, maintain, success, great);
        }

        public static long GetTributeTarget(int day)
        {
            int d = Math.Max(1, day);
            if (d <= DailyTributes.Length)
            {
                return DailyTributes[d - 1];
            }
            return (long)Math.Round(4000000.0 * Math.Pow(1.30, d - 24));
        }

        public static int GetBossAttackPower(long swordValue)
        {
            long v = Math.Max(BaseSwordValue, swordValue);
            return Math.Max(15, (int)Math.Round(Math.Sqrt((double)v / BaseSwordValue) * 1.91));
        }

        public static long GetGhostItemPrice(GhostItemDef item, int day)
        {
            long tribute = GetTributeTarget(day);
            double raw = Math.Max(item.MinPrice, tribute * item.TributeRate);
            return (long)(Math.Ceiling(raw / 10.0) * 10.0);
        }

        public static string GetSwordTierTitle(int level)
        {
            if (level >= 30) return "弑龙终极剑";
            if (level >= 25) return "破界圣剑";
            if (level >= 20) return "镇岳神剑";
            if (level >= 15) return "赤霄灵剑";
            if (level >= 10) return "寒光名剑";
            if (level >= 6) return "玄铁利剑";
            if (level >= 3) return "百炼钢剑";
            if (level >= 1) return "锻铁剑";
            return "粗铁剑胚";
        }

        public static string FormatGold(long value)
        {
            if (value >= 100_000_000L)
            {
                return (value / 100_000_000.0).ToString("0.##") + "亿";
            }
            if (value >= 1_000_000L)
            {
                return (value / 10_000.0).ToString("0.#") + "万";
            }
            return value.ToString("N0");
        }
    }
}
