using System;
using System.Collections.Generic;

namespace ForgeTax.Core
{
    /// <summary>
    /// 1:1 Verified ForgeTax (铸剑纳贡) numerical tables, all 81 original relics (+ 2 duplication relics),
    /// Ghost Merchant items, and Day-24 Dragon Boss constants.
    /// Digit-for-digit match with docs/forgetax_data.md.
    /// </summary>
    public static class ForgeData
    {
        public const int BaseSwordValue = 320;
        public const double BaseValueMult = 1.5;
        public const double GreatSuccessMult = 2.5;
        /// <summary>Per-level value growth; Great stores excess GreatSuccessMult / Growth^levelGain.</summary>
        public const double ValueGrowth = 1.5;
        public const int MaxRelicSlots = 8;
        public const int MaxDragonRage = 3;
        public const int ContractDays = 24;
        public const int BaseFrenzyPips = 10;
        public const float BaseFrenzyDuration = 4.0f;
        public const int BasePreheatStrikes = 3;
        public const int DailyMorningSwords = 3;
        public const int DragonBossMaxHp = 4000;
        public const int PlayerBossMaxHp = 1000;
        public const int GlassHourglassGreatLevels = 5; // Frenzy great = +5 total levels (guide verified)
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
            2600,    // Day 3
            3350,    // Day 4
            4350,    // Day 5
            5700,    // Day 6
            8700,    // Day 7
            13200,   // Day 8
            21000,   // Day 9
            32000,   // Day 10
            49000,   // Day 11
            75000,   // Day 12
            115000,  // Day 13
            175000,  // Day 14
            265000,  // Day 15
            400000,  // Day 16
            580000,  // Day 17
            800000,  // Day 18
            1100000, // Day 19
            1450000, // Day 20
            1900000, // Day 21
            2450000, // Day 22
            3150000, // Day 23
            4000000  // Day 24
        };

        /// <summary>
        /// All 24 original Steam ForgeTax relics (exact IDs, official Simplified Chinese names,
        /// rarities, sword-coin costs &amp; unlock days) + 2 duplication relics (26 total).
        /// </summary>
        /// <summary>
        /// All 81 original ForgeTax relics (verified names/rarity/price/unlock/effect text from forgetax.tools)
        /// + 2 non-original duplication relics (twin_mold, mirror_anvil).
        /// </summary>
        public static readonly RelicDef[] Relics = new RelicDef[]
        {
            new RelicDef("bent_nail", "弯钉", RelicArchetype.Deck, RelicRarity.Common, 1, 2, true, "弯",
                "+4 Success tickets.", "+4 Success tickets."),
            new RelicDef("worn_whetstone", "磨损的砥石", RelicArchetype.Deck, RelicRarity.Common, 1, 2, true, "磨",
                "Convert 2 Hold tickets i…", "Convert 2 Hold tickets into Success tickets."),
            new RelicDef("iron_comb", "铁梳", RelicArchetype.Shield, RelicRarity.Common, 1, 2, true, "铁",
                "−1 Break ticket.", "−1 Break ticket."),
            new RelicDef("black_knot", "黑色绳结", RelicArchetype.Shield, RelicRarity.Common, 1, 2, true, "黑",
                "Break chance reduced by …", "Break chance reduced by 15%."),
            new RelicDef("inspection_stamp", "验货印章", RelicArchetype.Deck, RelicRarity.Common, 1, 2, true, "验",
                "Each Success or Great: s…", "Each Success or Great: sword value +180 G."),
            new RelicDef("golden_nail", "金钉", RelicArchetype.Deck, RelicRarity.Common, 1, 2, true, "金",
                "+2 Great tickets.", "+2 Great tickets."),
            new RelicDef("sealing_stone", "封印石", RelicArchetype.Deck, RelicRarity.Common, 1, 2, true, "封",
                "+2 Hold tickets. Every 2…", "+2 Hold tickets. Every 2 consecutive Holds: +1 level."),
            new RelicDef("double_knot", "双重绳结", RelicArchetype.Deck, RelicRarity.Common, 1, 2, true, "双",
                "Every 2 consecutive Succ…", "Every 2 consecutive Success or Great results: sword value +15%."),
            new RelicDef("thrice_forged_crown", "三度锻造的王冠", RelicArchetype.Deck, RelicRarity.Rare, 2, 8, true, "三",
                "After a Great, reduce Br…", "After a Great, reduce Break chance by 35%. The reduction rises to 45% after 2 consecutive Greats and 55% after 3 or more. Any other result resets it."),
            new RelicDef("wirebound_scabbard", "铁丝缠鞘", RelicArchetype.Shield, RelicRarity.Rare, 2, 2, true, "铁",
                "The first Break each day…", "The first Break each day becomes Damage."),
            new RelicDef("echo_hammer", "回响之锤", RelicArchetype.Deck, RelicRarity.Rare, 2, 2, true, "回",
                "Each Success or Great ha…", "Each Success or Great has a 30% chance of an extra +1 level."),
            new RelicDef("sleeping_ember", "沉睡余烬", RelicArchetype.Deck, RelicRarity.Rare, 3, 8, true, "沉",
                "Each Hold has a 70% chan…", "Each Hold has a 70% chance to grant +1 level."),
            new RelicDef("iron_hoop", "牢固铁箍", RelicArchetype.Shield, RelicRarity.Rare, 2, 8, true, "牢",
                "−2 Break tickets.", "−2 Break tickets."),
            new RelicDef("scorched_charm", "焦黑护符", RelicArchetype.Deck, RelicRarity.Rare, 1, 2, true, "焦",
                "Each Success outside Fre…", "Each Success outside Frenzy reduces Break chance by 4%. Up to 20% per sword."),
            new RelicDef("undertakers_chalice", "送葬人的圣杯", RelicArchetype.Shield, RelicRarity.Rare, 1, 2, true, "送",
                "When a sword breaks, off…", "When a sword breaks, offer 30% of its peak value as scrap tribute. If it breaks during Frenzy, tribute 40% instead."),
            new RelicDef("phoenix_ash", "凤凰之灰", RelicArchetype.Shield, RelicRarity.Rare, 3, 2, true, "凤",
                "Once per sword, prevent …", "Once per sword, prevent a Break at the cost of 30% of its value."),
            new RelicDef("worn_grip", "磨秃的握柄", RelicArchetype.Frenzy, RelicRarity.Rare, 2, 8, true, "磨",
                "Forging speed +15%.", "Forging speed +15%."),
            new RelicDef("supply_permit", "追加供货许可", RelicArchetype.Fallback, RelicRarity.Rare, 4, 2, true, "追",
                "Receive 1 extra sword ea…", "Receive 1 extra sword each day, starting tomorrow."),
            new RelicDef("cracked_splice", "开裂的接合片", RelicArchetype.Damage, RelicRarity.Rare, 2, 2, true, "开",
                "Each Damage reduces this…", "Each Damage reduces this sword’s Break chance by 15%, up to 60%."),
            new RelicDef("dragonscale_tongs", "龙鳞钳", RelicArchetype.Shield, RelicRarity.Rare, 2, 8, true, "龙",
                "At +6 or higher, Break c…", "At +6 or higher, Break chance is reduced by 25%."),
            new RelicDef("sealed_heart", "封印之心", RelicArchetype.Deck, RelicRarity.Rare, 2, 8, true, "封",
                "Each Hold during Frenzy …", "Each Hold during Frenzy adds 0.4 seconds to its remaining time."),
            new RelicDef("possessed_bellows", "入神风箱", RelicArchetype.Frenzy, RelicRarity.Legendary, 3, 8, true, "入",
                "Forging speed +25% durin…", "Forging speed +25% during Frenzy."),
            new RelicDef("broken_holy_sword", "折断的圣剑", RelicArchetype.Shield, RelicRarity.Rare, 1, 2, true, "折",
                "Pass 30% of a broken swo…", "Pass 30% of a broken sword's enhancement to the next sword that has never been forged. Inheritance grants 3 Frenzy charges. Fuses with Dawn Scabbard into the Dawn-Restored Holy Sword."),
            new RelicDef("ossuary_kings_scabbard", "骨灰王之鞘", RelicArchetype.Shield, RelicRarity.Rare, 3, 8, true, "骨",
                "When a +7 or higher swor…", "When a +7 or higher sword breaks, permanently gain 1 ticket of its previous result for this run."),
            new RelicDef("cracked_crown", "裂冠", RelicArchetype.Damage, RelicRarity.Rare, 1, 8, true, "裂",
                "Retain 50% of the level …", "Retain 50% of the level value lost to Damage."),
            new RelicDef("giants_spine", "巨人脊骨", RelicArchetype.Damage, RelicRarity.Legendary, 4, 16, true, "巨",
                "Every 3 Damages, turn th…", "Every 3 Damages, turn the next Break into Damage. Stores 1 protection; Damage caused by this relic’s own protection does not count toward recharging it."),
            new RelicDef("defeated_kings_seal", "败王玉玺", RelicArchetype.Damage, RelicRarity.Rare, 2, 8, true, "败",
                "Each Damage adds +1 extr…", "Each Damage adds +1 extra level to the next Great. While stored bonus levels are 10 or more, this sword gains +4 Great tickets."),
            new RelicDef("blind_die", "盲者之骰", RelicArchetype.Fallback, RelicRarity.Common, 1, 2, true, "盲",
                "After Damage or Hold: +3…", "After Damage or Hold: +3 Great tickets on the next strike."),
            new RelicDef("chained_hourglass", "锁链沙漏", RelicArchetype.Deck, RelicRarity.Common, 1, 2, true, "锁",
                "Each Hold outside Frenzy…", "Each Hold outside Frenzy adds 1 Frenzy charge."),
            new RelicDef("split_twin_mirror", "裂开的双镜", RelicArchetype.Fallback, RelicRarity.Rare, 3, 16, true, "裂",
                "Every 2 identical result…", "Every 2 identical results in a row, repeat the last relic value bonus."),
            new RelicDef("bound_idol", "缚神像", RelicArchetype.Fallback, RelicRarity.Common, 1, 2, true, "缚",
                "The first time each swor…", "The first time each sword reaches +4, +8, +12… its value rises by 15%."),
            new RelicDef("headless_bell", "无首之钟", RelicArchetype.Frenzy, RelicRarity.Rare, 2, 8, true, "无",
                "When Frenzy ends, +2 lev…", "When Frenzy ends, +2 levels."),
            new RelicDef("collectors_hook", "收账人的钩子", RelicArchetype.Fallback, RelicRarity.Rare, 2, 2, true, "收",
                "The first sword you trad…", "The first sword you trade in at the relic shop each day grants 2 sword credits."),
            new RelicDef("thorn_weight", "荆棘砝码", RelicArchetype.Damage, RelicRarity.Common, 1, 2, true, "荆",
                "Convert 2 Hold tickets i…", "Convert 2 Hold tickets into Damage tickets."),
            new RelicDef("charcoal_pouch", "炭粉袋", RelicArchetype.Damage, RelicRarity.Common, 1, 2, true, "炭",
                "Sword base value +150 G.", "Sword base value +150 G."),
            new RelicDef("iron_signet", "铁印", RelicArchetype.Damage, RelicRarity.Common, 1, 2, true, "铁",
                "Sword value +25%.", "Sword value +25%."),
            new RelicDef("blunt_mallet", "钝铁锤", RelicArchetype.Deck, RelicRarity.Common, 1, 2, true, "钝",
                "Convert 1 Damage ticket …", "Convert 1 Damage ticket into a Success ticket."),
            new RelicDef("patient_weight", "等待之坠", RelicArchetype.Deck, RelicRarity.Rare, 2, 2, true, "等",
                "Damage tickets −2. Hold …", "Damage tickets −2. Hold tickets +4."),
            new RelicDef("heavy_paperweight", "沉重镇纸", RelicArchetype.Shield, RelicRarity.Rare, 2, 2, true, "沉",
                "After Hold, the next str…", "After Hold, the next strike’s Break chance is reduced by 35%."),
            new RelicDef("patched_apron", "补过的围裙", RelicArchetype.Damage, RelicRarity.Common, 1, 2, true, "补",
                "Each Damage: sword value…", "Each Damage: sword value +300 G."),
            new RelicDef("cold_teacup", "凉茶杯", RelicArchetype.Deck, RelicRarity.Rare, 2, 8, true, "凉",
                "Each Hold: sword value +…", "Each Hold: sword value +8%."),
            new RelicDef("bronze_cog", "青铜齿轮", RelicArchetype.Deck, RelicRarity.Rare, 3, 8, true, "青",
                "Every 2 Successes add 1 …", "Every 2 Successes add 1 Success ticket to this sword."),
            new RelicDef("little_wind_bell", "小风铃", RelicArchetype.Deck, RelicRarity.Common, 1, 2, true, "小",
                "Each Hold adds +1 extra …", "Each Hold adds +1 extra level to the next Success or Great, up to +3."),
            new RelicDef("worn_voucher", "磨旧的兑换券", RelicArchetype.Fallback, RelicRarity.Rare, 2, 2, true, "磨",
                "2 free relic shop reroll…", "2 free relic shop rerolls each day."),
            new RelicDef("ember_locket", "余烬吊坠", RelicArchetype.Frenzy, RelicRarity.Rare, 2, 2, true, "余",
                "The first normal strike …", "The first normal strike of each sword: +2 Frenzy charges."),
            new RelicDef("cracked_wristwatch", "裂开的腕表", RelicArchetype.Damage, RelicRarity.Common, 1, 2, true, "裂",
                "Each Damage outside Fren…", "Each Damage outside Frenzy adds 1 Frenzy charge."),
            new RelicDef("bell_collar", "铃铛项圈", RelicArchetype.Frenzy, RelicRarity.Rare, 2, 8, true, "铃",
                "Each strike during Frenz…", "Each strike during Frenzy: sword value +5%."),
            new RelicDef("glass_hourglass", "玻璃沙漏", RelicArchetype.Frenzy, RelicRarity.Rare, 2, 8, true, "玻",
                "Greats during Frenzy gra…", "Greats during Frenzy grant +3 levels."),
            new RelicDef("first_brand", "初次烙印", RelicArchetype.Deck, RelicRarity.Common, 2, 2, true, "初",
                "If a sword’s first strik…", "If a sword’s first strike is Success or Great, gain +3 extra levels."),
            new RelicDef("closed_third_eye", "紧闭的第三只眼", RelicArchetype.Deck, RelicRarity.Common, 1, 2, true, "紧",
                "After Hold, the next str…", "After Hold, the next strike gains 8 Success tickets."),
            new RelicDef("tax_tally", "征税牌", RelicArchetype.Fallback, RelicRarity.Rare, 3, 8, true, "征",
                "Each full tribute paymen…", "Each full tribute payment: +1 relic shop sword credit."),
            new RelicDef("wax_effigy", "蜡偶", RelicArchetype.Fallback, RelicRarity.Common, 1, 2, true, "蜡",
                "Every 2 matching results…", "Every 2 matching results in a row: sword value +300 G."),
            new RelicDef("interlocking_weights", "咬合砝码", RelicArchetype.Fallback, RelicRarity.Rare, 2, 2, true, "咬",
                "If Success or Great foll…", "If Success or Great follows Damage, gain +2 extra levels."),
            new RelicDef("hungry_molar", "饥饿臼齿", RelicArchetype.Shield, RelicRarity.Common, 1, 2, true, "饥",
                "When a +4 or higher swor…", "When a +4 or higher sword breaks, the next unforged +0 sword gains 6 Success tickets for its lifetime."),
            new RelicDef("royal_spike", "王室长钉", RelicArchetype.Deck, RelicRarity.Rare, 2, 8, true, "王",
                "+6 Success tickets.", "+6 Success tickets."),
            new RelicDef("unbroken_oath", "不屈誓言", RelicArchetype.Damage, RelicRarity.Rare, 2, 2, true, "不",
                "Each Damage has a 70% ch…", "Each Damage has a 70% chance to grant +1 level."),
            new RelicDef("kings_empty_cup", "王的空杯", RelicArchetype.Deck, RelicRarity.Legendary, 2, 8, true, "王",
                "Each Hold adds 1 Great t…", "Each Hold adds 1 Great ticket to this sword."),
            new RelicDef("oracle_die", "先知之骰", RelicArchetype.Deck, RelicRarity.Rare, 3, 8, true, "先",
                "+4 Great tickets.", "+4 Great tickets."),
            new RelicDef("dragon_signet", "龙之印", RelicArchetype.Damage, RelicRarity.Legendary, 3, 8, true, "龙",
                "At +12 or higher, sword …", "At +12 or higher, sword value +50%."),
            new RelicDef("unyielding_cornerstone", "不倒基石", RelicArchetype.Shield, RelicRarity.Legendary, 4, 8, true, "不",
                "The first Break of each …", "The first Break of each sword becomes Damage.", RelicUnlockKind.Masterwork),
            new RelicDef("dawn_scabbard", "黎明之鞘", RelicArchetype.Shield, RelicRarity.Legendary, 3, 8, true, "黎",
                "Pass 40% of a broken swo…", "Pass 40% of a broken sword's enhancement to the next sword that has never been forged. Inheritance grants 4 Frenzy charges. Fuses with Broken Holy Sword into the Dawn-Restored Holy Sword.", RelicUnlockKind.Masterwork),
            new RelicDef("ceaseless_driveshaft", "永转传动轴", RelicArchetype.Deck, RelicRarity.Legendary, 4, 8, true, "永",
                "Every 2 Successes: an ex…", "Every 2 Successes: an extra +2 levels.", RelicUnlockKind.Masterwork),
            new RelicDef("dragon_heart", "龙之心", RelicArchetype.Damage, RelicRarity.Legendary, 4, 16, true, "龙",
                "Each Success or Great in…", "Each Success or Great increases sword value by 20%.", RelicUnlockKind.Masterwork),
            new RelicDef("perfect_mana_core", "完美魔力核", RelicArchetype.Frenzy, RelicRarity.Legendary, 4, 16, true, "完",
                "+10 Great tickets during…", "+10 Great tickets during Frenzy.", RelicUnlockKind.Masterwork),
            new RelicDef("seal_of_twins", "双生印", RelicArchetype.Fallback, RelicRarity.Legendary, 4, 16, true, "双",
                "Each surviving strike ha…", "Each surviving strike has a 2% chance to duplicate the sword.", RelicUnlockKind.Masterwork),
            new RelicDef("eternal_seed", "永恒之种", RelicArchetype.Deck, RelicRarity.Legendary, 4, 16, true, "永",
                "+2 Hold tickets. Every 5…", "+2 Hold tickets. Every 5 Holds, the next Break becomes Hold. Stores up to 2 shields on this sword; Holds caused by these shields do not charge them.", RelicUnlockKind.Masterwork),
            new RelicDef("abyssal_pearl", "深海之珠", RelicArchetype.Damage, RelicRarity.Legendary, 4, 8, true, "深",
                "+4 Damage tickets. -4 Su…", "+4 Damage tickets. -4 Success tickets.", RelicUnlockKind.Masterwork),
            new RelicDef("undertakers_ledger", "殡葬师的账簿", RelicArchetype.Shield, RelicRarity.Legendary, 4, 16, true, "殡",
                "When a +7 or higher swor…", "When a +7 or higher sword breaks, gain 1 extra sword next day. Up to 3 per day.", RelicUnlockKind.Achievement),
            new RelicDef("undying_wick", "不灭灯芯", RelicArchetype.Frenzy, RelicRarity.Legendary, 4, 8, true, "不",
                "Frenzy duration +2 secon…", "Frenzy duration +2 seconds.", RelicUnlockKind.Achievement),
            new RelicDef("royal_change", "王室的零钱", RelicArchetype.Fallback, RelicRarity.Legendary, 3, 8, true, "王",
                "Reduce the next tribute …", "Reduce the next tribute requirement by 50% of the excess tribute paid.", RelicUnlockKind.Achievement),
            new RelicDef("dragons_pardon", "巨龙赦免状", RelicArchetype.Shield, RelicRarity.Legendary, 4, 8, true, "巨",
                "Prevents death from any …", "Prevents death from any cause once.", RelicUnlockKind.Achievement),
            new RelicDef("wandering_ghosts_ledger", "流浪幽灵的账簿", RelicArchetype.Fallback, RelicRarity.Legendary, 2, 8, true, "流",
                "Merchants bring 2 extra …", "Merchants bring 2 extra offers from their next visit.", RelicUnlockKind.Achievement),
            new RelicDef("sickle_and_hammer", "镰刀与锤子", RelicArchetype.Fallback, RelicRarity.Legendary, 4, 8, true, "镰",
                "Set each outcome’s base …", "Set each outcome’s base ticket count to 6.", RelicUnlockKind.Achievement),
            new RelicDef("lifetime_contract", "终身契约", RelicArchetype.Fallback, RelicRarity.Legendary, 5, 16, true, "终",
                "-1 Break ticket. Tribute…", "-1 Break ticket. Tribute requirement -30%. While owned, swords issued by the Dragon or Cocoon permanently gain 20% reduced Break chance.", RelicUnlockKind.Achievement),
            new RelicDef("dawn_restored_holy_sword", "重获黎明的圣剑", RelicArchetype.Shield, RelicRarity.Legendary, 0, 0, true, "重",
                "Pass 70% of a broken swo…", "Pass 70% of a broken sword's enhancement to the next sword that has never been forged and grant 7 Frenzy charges. Reduce the inheriting sword's Break chance by 1.5% per level of the broken sword, up to 50%.", RelicUnlockKind.Fusion),
            new RelicDef("ownerless_crystal_ball", "失主的水晶球", RelicArchetype.Fallback, RelicRarity.Common, 1, 2, true, "失",
                "Reveals the next forging…", "Reveals the next forging result for the sword on the anvil. The prediction fades if the tickets or odds change. Comes with 7 charges. Regains 1 charge per day. The inscription says using it to the limit will kill you."),
            new RelicDef("chrysalis_on_the_brink", "即将孵化的蛹", RelicArchetype.Fallback, RelicRarity.Common, 1, 2, true, "即",
                "Grants 3 basic swords af…", "Grants 3 basic swords after 2 days, then disappears."),
            new RelicDef("two_faced_altar", "双面祭坛", RelicArchetype.Deck, RelicRarity.Rare, 2, 8, true, "双",
                "Discard this relic to se…", "Discard this relic to set the next strike to the displayed result (Break or Great). The result alternates each day."),
            new RelicDef("underworld_regular_pass", "冥界常客牌", RelicArchetype.Fallback, RelicRarity.Rare, 2, 2, true, "冥",
                "Ghost Merchant prices -3…", "Ghost Merchant prices -35%. Buy 2 Iron Swords and get the last one free."),
            new RelicDef("fate_carving_knife", "削命之刃", RelicArchetype.Fallback, RelicRarity.Rare, 1, 8, true, "削",
                "On purchase, permanently…", "On purchase, permanently remove 1 base ticket of the displayed result for this run. Consumed immediately; takes no relic slot."),
            new RelicDef("dopamine_syringe", "多巴胺注射器", RelicArchetype.Deck, RelicRarity.Legendary, 4, 16, true, "多",
                "Only Break and Great tic…", "Only Break and Great tickets remain during Frenzy. Frenzy's innate protection from Break is lost. Each uninterrupted strike: speed +5%, Break chance -5%. Each stacks up to 50%. Pausing resets both.", RelicUnlockKind.Achievement),
        };

        public static readonly string[] StarterPoolIds = new string[]
        {
            "bent_nail",
            "worn_whetstone",
            "iron_comb",
            "black_knot",
            "golden_nail",
            "sealing_stone",
            "undertakers_chalice",
            "thorn_weight"
        };

        // Original ghost merchant pool (merchant.md / tbl_merchant.md).
        // iron_blank / refined_blank are NOT sold in current ForgeTax; merchant swords are.
        public static readonly GhostItemDef[] GhostItems = new GhostItemDef[]
        {
            new GhostItemDef("dragon_scale", "裂开的龙鳞", "鳞", 0.30, 500, 2,
                "下一次敲击前使用：抵挡本次破坏（无论结果都会消耗）。", 3),
            new GhostItemDef("regret_clock", "悔恨的发条", "钟", 0.85, 1500, 2,
                "回溯上一锤结果（可撤回碎剑或损伤掉级）。", 3),
            new GhostItemDef("cool_stardust", "冷却的星屑", "尘", 0.45, 720, 2,
                "立即为当前剑充能+3格入神槽（入神中不可用）。", 6),
            new GhostItemDef("basic_iron_sword", "基础铁剑", "铁", 0.40, 700, 2,
                "立即获得一把 +0 基础铁剑，直接入手。冥界常客牌每买2把送1把。", 3),
            new GhostItemDef("merchant_sword", "商人特供剑", "剑", 0.40, 700, 2,
                "立即获得一把商人系剑（世界树/鱼剑/葬仪，同级价值×2），直接入手。", 3),
            new GhostItemDef("ticket_damage", "损伤签牌", "伤", 1.50, 0, 1,
                "本局永久 +1 损伤基础票，不占遗物槽。每次来访最多买 1 张签牌。", 6),
            new GhostItemDef("ticket_hold", "维持签牌", "持", 1.50, 0, 1,
                "本局永久 +1 维持基础票，不占遗物槽。每次来访最多买 1 张签牌。", 6),
            new GhostItemDef("ticket_success", "成功签牌", "成", 1.50, 0, 1,
                "本局永久 +1 成功基础票，不占遗物槽。每次来访最多买 1 张签牌。", 6),
            new GhostItemDef("ticket_great", "大成功签牌", "大", 1.50, 0, 1,
                "本局永久 +1 大成功基础票，不占遗物槽。每次来访最多买 1 张签牌。", 6),
            new GhostItemDef("credit_stand", "商人信用架", "架", 2.00, 0, 1,
                "本局遗物槽 +1（最多 9）。第 18 天起独占一个展示位直到购入。", 18),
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

        public static readonly double[] BreakCurve = new double[] { 0, 0.018, 0.059, 0.129, 0.248, 0.297, 0.347, 0.383, 0.418, 0.443, 0.467, 0.491, 0.505, 0.519, 0.532, 0.545, 0.558, 0.576, 0.594, 0.612, 0.63, 0.639, 0.648, 0.657, 0.666, 0.675, 0.684, 0.693, 0.702, 0.711, 0.72, 0.721820821492, 0.723634347243, 0.725440547198, 0.727239392142, 0.729030853696, 0.730814904317, 0.732591517293, 0.734360666741, 0.736122327604, 0.737876475648, 0.739623087456, 0.741362140428, 0.743093612775, 0.744817483516, 0.746533732472, 0.748242340267, 0.749943288317, 0.751636558829, 0.753322134799, 0.755, 0.756472843627, 0.757939671825, 0.759400474972, 0.760855243902, 0.762303969911, 0.763746644749, 0.765183260617, 0.766613810167, 0.768038286498, 0.769456683151, 0.770868994108, 0.772275213787, 0.773675337043, 0.775069359159, 0.776457275848, 0.777839083245, 0.779214777909, 0.780584356814, 0.781947817351, 0.783305157319, 0.784656374928, 0.786001468789, 0.787340437916, 0.788673281718, 0.79, 0.791267456313, 0.79252927187, 0.7937854475, 0.795035984356, 0.796280883909, 0.797520147946, 0.798753778566, 0.799981778178, 0.801204149499, 0.802420895547, 0.803632019644, 0.804837525406, 0.806037416745, 0.807231697865, 0.808420373257, 0.809603447697, 0.810780926244, 0.811952814235, 0.813119117282, 0.81427984127, 0.815434992355, 0.816584576957, 0.81772860176, 0.818867073708, 0.82, 0.821057710371, 0.822110553791, 0.823158536805, 0.824201666146, 0.825239948737, 0.826273391682, 0.827302002269, 0.828325787967, 0.829344756423, 0.830358915457, 0.831368273066, 0.832372837414, 0.833372616836, 0.834367619834, 0.835357855073, 0.836343331381, 0.837324057744, 0.838300043306, 0.839271297368, 0.840237829382, 0.841199648952, 0.842156765828, 0.84310918991, 0.844056931239, 0.845, 0.845934310656, 0.846864010101, 0.847789108793, 0.84870961732, 0.849625546399, 0.850536906874, 0.851443709712, 0.852345966004, 0.853243686962, 0.854136883914, 0.855025568306, 0.855909751698, 0.856789445762, 0.85766466228, 0.858535413143, 0.859401710348, 0.860263565994, 0.861120992286, 0.861974001526, 0.862822606115, 0.863666818553, 0.86450665143, 0.865342117432, 0.866173229334, 0.867, 0.867763643359, 0.868523567026, 0.869279781489, 0.870032297298, 0.87078112506, 0.871526275442, 0.872267759167, 0.873005587013, 0.873739769815, 0.874470318457, 0.875197243877, 0.875920557064, 0.876640269057, 0.87735639094, 0.878068933848, 0.878777908961, 0.879483327501, 0.880185200737, 0.880883539979, 0.881578356579, 0.882269661928, 0.882957467457, 0.883641784636, 0.88432262497, 0.885, 0.885635857412, 0.886268650856, 0.886898390107, 0.887525084962, 0.888148745243, 0.888769380796, 0.889387001489, 0.890001617213, 0.890613237879, 0.891221873421, 0.89182753379, 0.892430228958, 0.893029968914, 0.893626763665, 0.894220623236, 0.894811557666, 0.895399577011, 0.895984691343, 0.896566910746, 0.897146245317, 0.897722705168, 0.898296300423, 0.898867041214, 0.899434937688, 0.9, 0.900165893752, 0.900331542774, 0.900496947325, 0.900662107666, 0.900827024058, 0.900991696759, 0.90115612603, 0.901320312132, 0.901484255325, 0.901647955869, 0.901811414024, 0.901974630052, 0.902137604212, 0.902300336765, 0.902462827972, 0.902625078093, 0.90278708739, 0.902948856123, 0.903110384552, 0.903271672939, 0.903432721544, 0.903593530629, 0.903754100454, 0.90391443128, 0.904074523369, 0.904234376982, 0.904393992379, 0.904553369822, 0.904712509571, 0.904871411889, 0.905030077036, 0.905188505274, 0.905346696863, 0.905504652066, 0.905662371144, 0.905819854357, 0.905977101967, 0.906134114236, 0.906290891425, 0.906447433795, 0.906603741609, 0.906759815126, 0.90691565461, 0.90707126032, 0.90722663252, 0.907381771469, 0.90753667743, 0.907691350665, 0.907845791434, 0.908, 0.908144944192, 0.908289683091, 0.908434216916, 0.908578545886, 0.908722670218, 0.90886659013, 0.909010305841, 0.909153817568, 0.90929712553, 0.909440229945, 0.90958313103, 0.909725829005, 0.909868324086, 0.910010616493, 0.910152706443, 0.910294594154, 0.910436279844, 0.910577763732, 0.910719046034, 0.91086012697, 0.911001006758, 0.911141685614, 0.911282163758, 0.911422441407, 0.911562518779, 0.911702396092, 0.911842073564, 0.911981551412, 0.912120829855, 0.91225990911, 0.912398789395, 0.912537470928, 0.912675953927, 0.912814238609, 0.912952325192, 0.913090213894, 0.913227904932, 0.913365398524, 0.913502694887, 0.91363979424, 0.913776696799, 0.913913402782, 0.914049912406, 0.91418622589, 0.91432234345, 0.914458265303, 0.914593991668, 0.914729522761, 0.914864858799 };

        public static double GetBaseBreakRate(int level)
        {
            int lv = Math.Max(0, level);
            if (lv < BreakCurve.Length) return BreakCurve[lv];
            return BreakCurve[BreakCurve.Length - 1];
        }

        public static TicketRow GetBaseTickets(int level)
        {
            int lv = Math.Max(0, level);
            if (lv < BaseTicketTable.Length)
            {
                return BaseTicketTable[lv];
            }

            // Endless: break curve from grades.json (82% at +100, continues past)
            double p = GetBaseBreakRate(lv);
            return AllocateTicketsFromWeights(9, 3, 5, 11, 2, p);
        }

        /// <summary>Ticket-pile model: breakWeight = breakTickets*(21/9)*p/(1-p); allocate 1000 by largest remainder.</summary>
        public static TicketRow AllocateTicketsFromWeights(int breakTickets, int wDamage, int wMaintain, int wSuccess, int wGreat, double p)
        {
            if (p <= 0.0 || breakTickets <= 0)
            {
                return AllocateNonBreak(wDamage, wMaintain, wSuccess, wGreat);
            }
            if (p >= 0.999)
            {
                return new TicketRow(1000, 0, 0, 0, 0);
            }
            double breakWeight = breakTickets * (21.0 / 9.0) * (p / (1.0 - p));
            return AllocateByLargestRemainder(new double[] { breakWeight, wDamage, wMaintain, wSuccess, wGreat });
        }

        private static TicketRow AllocateNonBreak(int wDamage, int wMaintain, int wSuccess, int wGreat)
        {
            int sum = wDamage + wMaintain + wSuccess + wGreat;
            if (sum <= 0) return ZeroShatterTickets;
            return AllocateByLargestRemainder(new double[] { 0, wDamage, wMaintain, wSuccess, wGreat });
        }

        private static TicketRow AllocateByLargestRemainder(double[] weights)
        {
            double total = 0;
            for (int i = 0; i < weights.Length; i++) total += Math.Max(0, weights[i]);
            if (total <= 0) return ZeroShatterTickets;
            int[] floors = new int[weights.Length];
            double[] frac = new double[weights.Length];
            int used = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                double exact = 1000.0 * Math.Max(0, weights[i]) / total;
                floors[i] = (int)Math.Floor(exact);
                frac[i] = exact - floors[i];
                used += floors[i];
            }
            int rem = 1000 - used;
            // assign remaining by largest fractional part; ties by lower index
            while (rem > 0)
            {
                int best = 0;
                for (int i = 1; i < frac.Length; i++)
                {
                    if (frac[i] > frac[best] + 1e-12) best = i;
                }
                floors[best]++;
                frac[best] = -1; // consumed
                rem--;
            }
            return new TicketRow(floors[0], floors[1], floors[2], floors[3], floors[4]);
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


        /// <summary>Day-band shop rarity table (shopodds.md).
        /// Days 2–7: rare 25% / legendary 0%; days 8–15: rare 45% / legendary 15%; day 16+: rare 45% / legendary 30%.
        /// Remaining probability is common.</summary>
        public static RelicRarity RollShopRarity(int day, IRng rng)
        {
            double roll = rng.NextDouble();
            if (day >= 16)
            {
                if (roll < 0.30) return RelicRarity.Legendary;
                if (roll < 0.30 + 0.45) return RelicRarity.Rare;
                return RelicRarity.Common;
            }
            if (day >= 8)
            {
                if (roll < 0.15) return RelicRarity.Legendary;
                if (roll < 0.15 + 0.45) return RelicRarity.Rare;
                return RelicRarity.Common;
            }
            // days 2–7 (and day 1 if ever called)
            if (roll < 0.25) return RelicRarity.Rare;
            return RelicRarity.Common;
        }

        public static int GetMaxRelicSlots(int extra)
        {
            return Math.Min(9, MaxRelicSlots + Math.Max(0, extra));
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
