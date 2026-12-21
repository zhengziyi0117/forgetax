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
                "The first Break of each …", "The first Break of each sword becomes Damage."),
            new RelicDef("dawn_scabbard", "黎明之鞘", RelicArchetype.Shield, RelicRarity.Legendary, 3, 8, true, "黎",
                "Pass 40% of a broken swo…", "Pass 40% of a broken sword's enhancement to the next sword that has never been forged. Inheritance grants 4 Frenzy charges. Fuses with Broken Holy Sword into the Dawn-Restored Holy Sword."),
            new RelicDef("ceaseless_driveshaft", "永转传动轴", RelicArchetype.Deck, RelicRarity.Legendary, 4, 8, true, "永",
                "Every 2 Successes: an ex…", "Every 2 Successes: an extra +2 levels."),
            new RelicDef("dragon_heart", "龙之心", RelicArchetype.Damage, RelicRarity.Legendary, 4, 16, true, "龙",
                "Each Success or Great in…", "Each Success or Great increases sword value by 20%."),
            new RelicDef("perfect_mana_core", "完美魔力核", RelicArchetype.Frenzy, RelicRarity.Legendary, 4, 16, true, "完",
                "+10 Great tickets during…", "+10 Great tickets during Frenzy."),
            new RelicDef("seal_of_twins", "双生印", RelicArchetype.Fallback, RelicRarity.Legendary, 4, 16, true, "双",
                "Each surviving strike ha…", "Each surviving strike has a 2% chance to duplicate the sword."),
            new RelicDef("eternal_seed", "永恒之种", RelicArchetype.Deck, RelicRarity.Legendary, 4, 16, true, "永",
                "+2 Hold tickets. Every 5…", "+2 Hold tickets. Every 5 Holds, the next Break becomes Hold. Stores up to 2 shields on this sword; Holds caused by these shields do not charge them."),
            new RelicDef("abyssal_pearl", "深海之珠", RelicArchetype.Damage, RelicRarity.Legendary, 4, 8, true, "深",
                "+4 Damage tickets. -4 Su…", "+4 Damage tickets. -4 Success tickets."),
            new RelicDef("undertakers_ledger", "殡葬师的账簿", RelicArchetype.Shield, RelicRarity.Legendary, 4, 16, true, "殡",
                "When a +7 or higher swor…", "When a +7 or higher sword breaks, gain 1 extra sword next day. Up to 3 per day."),
            new RelicDef("undying_wick", "不灭灯芯", RelicArchetype.Frenzy, RelicRarity.Legendary, 4, 8, true, "不",
                "Frenzy duration +2 secon…", "Frenzy duration +2 seconds."),
            new RelicDef("royal_change", "王室的零钱", RelicArchetype.Fallback, RelicRarity.Legendary, 3, 8, true, "王",
                "Reduce the next tribute …", "Reduce the next tribute requirement by 50% of the excess tribute paid."),
            new RelicDef("dragons_pardon", "巨龙赦免状", RelicArchetype.Shield, RelicRarity.Legendary, 4, 8, true, "巨",
                "Prevents death from any …", "Prevents death from any cause once."),
            new RelicDef("wandering_ghosts_ledger", "流浪幽灵的账簿", RelicArchetype.Fallback, RelicRarity.Legendary, 2, 8, true, "流",
                "Merchants bring 2 extra …", "Merchants bring 2 extra offers from their next visit."),
            new RelicDef("sickle_and_hammer", "镰刀与锤子", RelicArchetype.Fallback, RelicRarity.Legendary, 4, 8, true, "镰",
                "Set each outcome’s base …", "Set each outcome’s base ticket count to 6."),
            new RelicDef("lifetime_contract", "终身契约", RelicArchetype.Fallback, RelicRarity.Legendary, 5, 16, true, "终",
                "-1 Break ticket. Tribute…", "-1 Break ticket. Tribute requirement -30%. While owned, swords issued by the Dragon or Cocoon permanently gain 20% reduced Break chance."),
            new RelicDef("dawn_restored_holy_sword", "重获黎明的圣剑", RelicArchetype.Shield, RelicRarity.Legendary, 0, 0, true, "重",
                "Pass 70% of a broken swo…", "Pass 70% of a broken sword's enhancement to the next sword that has never been forged and grant 7 Frenzy charges. Reduce the inheriting sword's Break chance by 1.5% per level of the broken sword, up to 50%."),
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
                "Only Break and Great tic…", "Only Break and Great tickets remain during Frenzy. Frenzy's innate protection from Break is lost. Each uninterrupted strike: speed +5%, Break chance -5%. Each stacks up to 50%. Pausing resets both."),
            new RelicDef("twin_mold", "双剑铸模", RelicArchetype.Duplicate, RelicRarity.Rare, 3, 2, false, "模",
                "每日一次复制锤击", "【扩展】每日一次：下一次成功/大成功额外再结算一次同结果等级。"),
            new RelicDef("mirror_anvil", "镜面铁砧", RelicArchetype.Duplicate, RelicRarity.Legendary, 4, 8, false, "镜",
                "每局一次完美复刻", "【扩展】每局一次：完整复制当前剑（同等级/倍率/附加值）到剑架；若满位改为获得 50% 金币。")
        };

        /// <summary>Day 1 starter relic pool (all 1-sword-coin Day-2-unlocked original relics).</summary>
        /// <summary>Day 1 starter 3-pick-1 pool (verified original fixed 8).</summary>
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
