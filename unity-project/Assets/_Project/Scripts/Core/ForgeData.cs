using System;
using System.Collections.Generic;

namespace ForgeTax.Core
{
    /// <summary>
    /// Verified ForgeTax (铸剑纳贡) numerical tables, relics, Ghost Merchant items, and Boss constants.
    /// Exact match with docs/forgetax_data.md and minigame/src/data.js.
    /// </summary>
    public static class ForgeData
    {
        public const int BaseSwordValue = 320;
        public const double BaseValueMult = 1.5;
        public const double RoyalSealValueMult = 1.56;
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
        public const string WeChatAppId = "wx8e52128359dceac9";
        public const string GameTitle = "铁匠造剑铺";

        /// <summary>
        /// Exact 31-row 1000-ticket probability table (+0 to +30). Every row sums to 1000.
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

        /// <summary>Verified 24-day Dragon Tribute targets (Day 1 = 1,800 -> Day 8 = 13,200 -> Day 16 = 400,000 -> Day 24 = 4,000,000).</summary>
        public static readonly long[] DailyTributes = new long[]
        {
            1800,    // Day 1
            2100,    // Day 2
            2600,    // Day 3 (Ghost Merchant)
            3350,    // Day 4
            4350,    // Day 5
            5700,    // Day 6 (Ghost Merchant)
            8700,    // Day 7
            13200,   // Day 8 (Checkpoint 1)
            21000,   // Day 9 (Ghost Merchant)
            32000,   // Day 10
            49000,   // Day 11
            75000,   // Day 12 (Ghost Merchant)
            115000,  // Day 13
            175000,  // Day 14
            265000,  // Day 15 (Ghost Merchant)
            400000,  // Day 16 (Checkpoint 2)
            580000,  // Day 17
            800000,  // Day 18 (Ghost Merchant)
            1100000, // Day 19
            1450000, // Day 20
            1900000, // Day 21 (Ghost Merchant)
            2450000, // Day 22
            3150000, // Day 23
            4000000  // Day 24 (Final Tribute -> Dragon Boss)
        };

        /// <summary>20 verified relics across 5 archetypes (4 each).</summary>
        public static readonly RelicDef[] Relics = new RelicDef[]
        {
            // Damage archetype (损伤流)
            new RelicDef("cracked_joint", "开裂的接合片", RelicArchetype.Damage, RelicRarity.Rare, 1, "裂",
                "损伤降破坏率15%(上限60%)", "当前剑每受1次损伤，其破坏率相对降低15%（最高4层共-60%）。"),
            new RelicDef("giant_spine", "巨人脊骨", RelicArchetype.Damage, RelicRarity.Legendary, 2, "脊",
                "每2次损伤存1盾免碎转损伤", "每累计触发2次损伤，储存1层脊骨盾（上限3层），抵挡下次破坏并转为损伤。"),
            new RelicDef("split_crown", "裂冠", RelicArchetype.Damage, RelicRarity.Rare, 1, "冠",
                "损伤返还50%基础价值金币", "锻打触发损伤掉级时，立即返还该剑基础价值50%的金币。"),
            new RelicDef("pain_temper", "败王玉玺", RelicArchetype.Damage, RelicRarity.Rare, 1, "玺",
                "损伤后下锤大成功+120签", "剑胚触发损伤后，该剑下一锤大成功签牌+120（+12.0%）。"),

            // Shield archetype (保碎流)
            new RelicDef("unyielding_stone", "不倒基石", RelicArchetype.Shield, RelicRarity.Legendary, 2, "基",
                "每把新剑首次破坏转维持", "每把剑首次触发破坏时，强制免碎并转为维持。"),
            new RelicDef("wire_sheath", "铁丝缠鞘", RelicArchetype.Shield, RelicRarity.Rare, 2, "鞘",
                "每日首碎抵消并+1级", "每天首次触发破坏被完全抵消，并使该剑逆势强化+1级。"),
            new RelicDef("ember_armor", "余烬护甲", RelicArchetype.Shield, RelicRarity.Common, 1, "烬",
                "熔炉预热免碎+2锤(共5锤)", "熔炉预热提供的免碎保护从前3锤提升至前5锤。"),
            new RelicDef("steady_anvil", "黑色绳结", RelicArchetype.Shield, RelicRarity.Common, 1, "结",
                "基础破坏签牌-60转维持", "所有锻打的基础破坏签牌-60（-6.0%），转移至维持。"),

            // Fallback archetype (兜底流)
            new RelicDef("undertaker_chalice", "送葬人的圣杯", RelicArchetype.Fallback, RelicRarity.Rare, 2, "杯",
                "碎剑30%峰值价值计入贡额", "剑碎裂时，将其历史最高价值的30%直接计入今日纳贡额度。"),
            new RelicDef("broken_excalibur", "折断的圣剑", RelicArchetype.Fallback, RelicRarity.Rare, 2, "圣",
                "碎剑40%等级继承给下把新剑", "剑碎裂时，将其40%强化等级（至少+1）继承给下一把未敲新剑。"),
            new RelicDef("ash_tax", "灰烬税契", RelicArchetype.Fallback, RelicRarity.Common, 1, "契",
                "碎剑获20%峰值价值金币", "剑碎裂时，获得该剑历史最高价值20%的金币补偿。"),
            new RelicDef("smith_will", "铁匠遗嘱", RelicArchetype.Fallback, RelicRarity.Common, 1, "嘱",
                "缺口≤15%免怒气(局限2次)", "摇铃交贡时若缺口不超过15%，免除本次巨龙怒气（每局最多2次）。"),

            // Frenzy archetype (入神流)
            new RelicDef("zealot_bellows", "余烬吊坠", RelicArchetype.Frenzy, RelicRarity.Rare, 2, "坠",
                "入神充能减2锤(8锤触发)", "入神槽所需充能锤数由10锤降至8锤。"),
            new RelicDef("focus_censer", "玻璃沙漏", RelicArchetype.Frenzy, RelicRarity.Rare, 1, "漏",
                "入神时长+1.5秒(共5.5秒)", "入神狂敲持续时间从4.0秒延长至5.5秒。"),
            new RelicDef("swift_arm", "完美魔力核", RelicArchetype.Frenzy, RelicRarity.Legendary, 1, "核",
                "入神期间大成功+100签", "入神状态期间，大成功签牌+100（+10.0%）。"),
            new RelicDef("star_hammer", "铃铛项圈", RelicArchetype.Frenzy, RelicRarity.Rare, 1, "铃",
                "入神无损伤结束时+1级", "入神结束时，若期间未触发任何损伤，该剑额外+1级。"),

            // Econ / Duplication archetype (复制与经济流)
            new RelicDef("twin_seal", "双生印", RelicArchetype.Econ, RelicRarity.Legendary, 2, "双",
                "6%概率复制同级剑(日限2)", "每次锻打有6%概率在剑架复制一把同等级的剑（每日最多2次）。"),
            new RelicDef("royal_seal", "双重绳结", RelicArchetype.Econ, RelicRarity.Legendary, 2, "印",
                "每级价值倍率×1.5→×1.56", "每升1级的剑价值倍率从×1.5提升至×1.56，高阶复利翻倍。"),
            new RelicDef("gilded_hilt", "鎏金剑柄", RelicArchetype.Econ, RelicRarity.Common, 1, "柄",
                "晨间新剑基础价值+50%", "每天早上送来的基础剑胚基础价值+50%（320G→480G）。"),
            new RelicDef("greed_scale", "贪婪天平", RelicArchetype.Econ, RelicRarity.Common, 1, "秤",
                "贡台结算金币收益+40%", "摇响贡铃结算上交的剑时，转化获得的金币额外+40%。")
        };

        /// <summary>Ghost Merchant inventory (visits every 3 days: Day 3, 6, 9, ...).</summary>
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

        private static readonly Dictionary<string, RelicDef> _relicMap;
        private static readonly Dictionary<string, GhostItemDef> _ghostItemMap;

        static ForgeData()
        {
            _relicMap = new Dictionary<string, RelicDef>(Relics.Length);
            foreach (var r in Relics) _relicMap[r.Id] = r;

            _ghostItemMap = new Dictionary<string, GhostItemDef>(GhostItems.Length);
            foreach (var g in GhostItems) _ghostItemMap[g.Id] = g;
        }

        public static RelicDef GetRelic(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _relicMap.TryGetValue(id, out var def) ? def : null;
        }

        public static GhostItemDef GetGhostItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _ghostItemMap.TryGetValue(id, out var def) ? def : null;
        }

        public static TicketRow GetBaseTickets(int level)
        {
            int lv = Math.Max(0, level);
            if (lv < BaseTicketTable.Length)
            {
                return BaseTicketTable[lv];
            }

            // Endless +31 and above: shatter rises +5/lvl capped at 850, remainder split 3:5:11:2
            int extra = lv - 30;
            int shatter = Math.Min(850, 720 + extra * 5);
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
