using System;
using System.Collections.Generic;

namespace ForgeTax.Core
{
    public enum SwordSource : byte { Delivered = 0, Merchant = 1, Dragon = 2, Chrysalis = 3 }
    public enum DeliveryLane : byte { CitadelHoly = 0, SawDragon = 1, RuneSplit = 2, None = 255 }
    public enum SwordFamily : byte
    {
        Basic = 0,
        LaneCitadelHoly = 1, LaneSawDragon = 2, LaneRuneSplit = 3,
        Citadel = 10, Holy = 11, Sawblade = 12, Dragonfang = 13, Runeblade = 14, Splitblade = 15,
        WorldTree = 20, Fishblade = 21, Funerary = 22
    }

    [Serializable]
    public sealed class SwordFormDef
    {
        public string Id;
        public string NameEn;
        public string NameZh;
        public int GradeMin;
        public int GradeMax;
        public SwordFamily Family;
        public SwordSource Source;
        public int AppearanceId;
        public bool NameZhVerified;
        public string MeshFile;
        public SwordFormDef(string id, string nameEn, string nameZh, int gradeMin, int gradeMax,
            SwordFamily family, SwordSource source, int appearanceId, bool nameZhVerified)
        {
            Id = id; NameEn = nameEn; NameZh = nameZh; GradeMin = gradeMin; GradeMax = gradeMax;
            Family = family; Source = source; AppearanceId = appearanceId; NameZhVerified = nameZhVerified;
            MeshFile = "Swords/" + id + ".obj";
        }
    }

    /// <summary>1:1 ForgeTax sword form table (forgetax.tools). Visual follows PeakLevel.</summary>
    public static class SwordForms
    {

    // Delivery lane rules (verified from forgetax.tools evolution tree):
    // - Each day's 3 delivered swords are shuffled across 3 lanes (one each).
    // - Lane sets the +9/+12 shape:
    //     LaneCitadelHoly -> Thick Iron Sword / Portable Iron Door -> Citadel OR Holy at +15
    //     LaneSawDragon   -> Angry Hunk of Metal / Biting Blade -> Sawblade OR Dragonfang at +15
    //     LaneRuneSplit   -> Shard of Magic / Awakening Blade -> Runeblade OR Splitblade at +15
    // - At delivery, a hidden 50/50 FamilyBranch is rolled; at +15 lane+branch pick the family.
    // - Merchant basic swords: WorldTree / Fishblade / Funerary rolled randomly; base value 640 G (2x).
    // - Visual form follows PeakLevel (highest grade ever), never reverts on Damage.

        public static readonly SwordFormDef[] All = new SwordFormDef[]
        {
            new SwordFormDef("worn_sword", "Worn Sword", "旧剑", 0, 2, SwordFamily.Basic, SwordSource.Delivered, 1, true),
            new SwordFormDef("refined_sword", "Refined Sword", "精修剑", 3, 5, SwordFamily.Basic, SwordSource.Delivered, 38, true),
            new SwordFormDef("decent_iron_sword", "Decent Iron Sword", "还算好用的铁剑", 6, 8, SwordFamily.Basic, SwordSource.Delivered, 39, true),
            new SwordFormDef("thick_iron_sword", "Thick Iron Sword", "厚铁剑", 9, 11, SwordFamily.LaneCitadelHoly, SwordSource.Delivered, 2, true),
            new SwordFormDef("angry_hunk_of_metal", "Angry Hunk of Metal", "暴躁铁块", 9, 11, SwordFamily.LaneSawDragon, SwordSource.Delivered, 4, true),
            new SwordFormDef("shard_of_magic", "Shard of Magic", "魔力碎片", 9, 11, SwordFamily.LaneRuneSplit, SwordSource.Delivered, 6, true),
            new SwordFormDef("portable_iron_door", "Portable Iron Door", "便携铁门", 12, 14, SwordFamily.LaneCitadelHoly, SwordSource.Delivered, 3, true),
            new SwordFormDef("biting_blade", "Biting Blade", "咬人剑", 12, 14, SwordFamily.LaneSawDragon, SwordSource.Delivered, 5, true),
            new SwordFormDef("awakening_blade", "Awakening Blade", "觉醒之剑", 12, 14, SwordFamily.LaneRuneSplit, SwordSource.Delivered, 7, true),
            new SwordFormDef("somethings_off_greatsword", "Something's Off with This Greatsword", "不太对劲的铁板巨剑", 15, 17, SwordFamily.Citadel, SwordSource.Delivered, 8, true),
            new SwordFormDef("double_plated_greatsword", "Double-Plated Greatsword", "双层铁板巨剑", 18, 20, SwordFamily.Citadel, SwordSource.Delivered, 40, true),
            new SwordFormDef("gate_torn_from_hinges", "A Gate Torn from Its Hinges", "整扇拆下的城门", 21, 23, SwordFamily.Citadel, SwordSource.Delivered, 9, true),
            new SwordFormDef("fortress_with_a_handle", "Fortress with a Handle", "带把手的要塞", 24, 26, SwordFamily.Citadel, SwordSource.Delivered, 10, true),
            new SwordFormDef("mountain_crushing_citadel", "Mountain-Crushing Citadel", "镇压山脉的城塞", 27, 29, SwordFamily.Citadel, SwordSource.Delivered, 11, true),
            new SwordFormDef("continent_cleaving_citadel", "Continent-Cleaving Iron Citadel", "劈开大陆的钢铁城塞", 30, 99, SwordFamily.Citadel, SwordSource.Delivered, 12, true),
            new SwordFormDef("lightbound_silver_sword", "Lightbound Silver Sword", "蕴光银剑", 15, 17, SwordFamily.Holy, SwordSource.Delivered, 13, true),
            new SwordFormDef("blessed_blade", "Blessed Blade", "铭刻祝福之剑", 18, 20, SwordFamily.Holy, SwordSource.Delivered, 41, true),
            new SwordFormDef("dawnblade", "Dawnblade", "破暗曙光之剑", 21, 23, SwordFamily.Holy, SwordSource.Delivered, 14, true),
            new SwordFormDef("blade_of_the_worthy_king", "Blade of the Worthy King", "试问王之资格的圣剑", 24, 26, SwordFamily.Holy, SwordSource.Delivered, 15, true),
            new SwordFormDef("sword_of_the_promised_dawn", "Sword of the Promised Dawn", "许诺黎明的圣剑", 27, 29, SwordFamily.Holy, SwordSource.Delivered, 16, true),
            new SwordFormDef("excalibur", "Excalibur", "埃克斯卡利伯", 30, 99, SwordFamily.Holy, SwordSource.Delivered, 17, true),
            new SwordFormDef("is_this_a_saw", "Is This a Saw or a Sword?", "这是锯还是剑", 15, 17, SwordFamily.Sawblade, SwordSource.Delivered, 18, true),
            new SwordFormDef("plate_chewing_sawblade", "Plate-Chewing Sawblade", "连铁板都啃的锯剑", 18, 20, SwordFamily.Sawblade, SwordSource.Delivered, 42, true),
            new SwordFormDef("interlocking_steel_sawblade", "Interlocking Steel Sawblade", "咬合转动的钢铁锯剑", 21, 23, SwordFamily.Sawblade, SwordSource.Delivered, 19, true),
            new SwordFormDef("steel_grinding_shredder", "Steel-Grinding Shredder", "噬钢粉碎剑", 24, 26, SwordFamily.Sawblade, SwordSource.Delivered, 20, true),
            new SwordFormDef("mountain_cutting_saw", "Mountain-Cutting Saw", "削平山脉的切割机", 27, 29, SwordFamily.Sawblade, SwordSource.Delivered, 21, true),
            new SwordFormDef("unstoppable_gears_of_ruin", "Unstoppable Gears of Ruin", "永不停转的毁灭锯齿", 30, 99, SwordFamily.Sawblade, SwordSource.Delivered, 22, true),
            new SwordFormDef("dragon_kings_fang", "Dragon King's Fang", "龙王的獠牙", 15, 17, SwordFamily.Dragonfang, SwordSource.Delivered, 23, true),
            new SwordFormDef("young_dragons_jaw", "Young Dragon's Jaw", "幼龙之颚", 18, 20, SwordFamily.Dragonfang, SwordSource.Delivered, 43, true),
            new SwordFormDef("young_dragons_maw", "Young Dragon's Maw", "幼龙的血盆大口", 21, 23, SwordFamily.Dragonfang, SwordSource.Delivered, 24, true),
            new SwordFormDef("wyvern_catching_hook", "Wyvern-Catching Hook", "钓飞龙的钩爪", 24, 26, SwordFamily.Dragonfang, SwordSource.Delivered, 25, true),
            new SwordFormDef("dragon_kings_guillotine", "Dragon King's Guillotine", "斩下龙王首级的断头台", 27, 29, SwordFamily.Dragonfang, SwordSource.Delivered, 26, true),
            new SwordFormDef("gram_fafnir", "Gram, Dragonslayer: Fafnir's Curse", "屠龙剑格拉姆：法夫尼尔的诅咒", 30, 99, SwordFamily.Dragonfang, SwordSource.Delivered, 27, true),
            new SwordFormDef("runescribed_blade", "Runescribed Blade", "铭咒符文剑", 15, 17, SwordFamily.Runeblade, SwordSource.Delivered, 28, true),
            new SwordFormDef("awakening_runeblade", "Awakening Runeblade", "魔力渐醒的符文剑", 18, 20, SwordFamily.Runeblade, SwordSource.Delivered, 44, true),
            new SwordFormDef("overcharged_blade", "Overcharged Blade", "魔力过载剑", 21, 23, SwordFamily.Runeblade, SwordSource.Delivered, 29, true),
            new SwordFormDef("archmages_arcane_engine", "Archmage's Arcane Engine", "大法师的魔力机关", 24, 26, SwordFamily.Runeblade, SwordSource.Delivered, 30, true),
            new SwordFormDef("reality_cracking_blade", "Reality-Cracking Blade", "斩裂现实之剑", 27, 29, SwordFamily.Runeblade, SwordSource.Delivered, 31, true),
            new SwordFormDef("akasha_blade_of_genesis", "Akasha, Blade of Genesis", "阿卡夏·创世之剑", 30, 99, SwordFamily.Runeblade, SwordSource.Delivered, 32, true),
            new SwordFormDef("broken_but_still_together", "Broken but Still Together", "断了也不散的剑", 15, 17, SwordFamily.Splitblade, SwordSource.Delivered, 33, true),
            new SwordFormDef("blade_that_hates_alone", "Blade That Hates Being Alone", "不想孤单的剑", 18, 20, SwordFamily.Splitblade, SwordSource.Delivered, 45, true),
            new SwordFormDef("blade_that_commands", "Blade That Commands Blades", "统御群剑之剑", 21, 23, SwordFamily.Splitblade, SwordSource.Delivered, 34, true),
            new SwordFormDef("shameless_blade", "Shameless Blade", "不讲武德的剑", 24, 26, SwordFamily.Splitblade, SwordSource.Delivered, 35, true),
            new SwordFormDef("lord_of_a_thousand_swords", "Lord of a Thousand Swords", "千剑之君", 27, 29, SwordFamily.Splitblade, SwordSource.Delivered, 36, true),
            new SwordFormDef("sovereign_of_blades", "Sovereign of Blades", "以气驭剑", 30, 99, SwordFamily.Splitblade, SwordSource.Delivered, 37, true),
            new SwordFormDef("fallen_branch", "Fallen Branch", "捡来的树枝", 0, 2, SwordFamily.WorldTree, SwordSource.Merchant, 100, true),
            new SwordFormDef("surprisingly_sturdy_branch", "Surprisingly Sturdy Branch", "意外结实的树枝", 3, 5, SwordFamily.WorldTree, SwordSource.Merchant, 101, true),
            new SwordFormDef("club_that_refuses_to_break", "Club That Refuses to Break", "死活不肯断的棍子", 6, 8, SwordFamily.WorldTree, SwordSource.Merchant, 102, true),
            new SwordFormDef("late_blooming_club", "Late-Blooming Club", "姗姗发芽的棍子", 9, 11, SwordFamily.WorldTree, SwordSource.Merchant, 103, true),
            new SwordFormDef("seed_begins_to_stir", "A Seed Begins to Stir", "似乎有什么在苏醒的种子", 12, 14, SwordFamily.WorldTree, SwordSource.Merchant, 104, true),
            new SwordFormDef("this_used_to_be_a_branch", "This Used to Be a Branch", "明明只是根树枝的棍子", 15, 17, SwordFamily.WorldTree, SwordSource.Merchant, 105, true),
            new SwordFormDef("forest_in_a_bud", "A Forest in a Bud", "孕育森林的花蕾", 18, 20, SwordFamily.WorldTree, SwordSource.Merchant, 106, true),
            new SwordFormDef("thousand_year_old_tree", "Thousand-Year-Old Tree", "千年古木", 21, 23, SwordFamily.WorldTree, SwordSource.Merchant, 107, true),
            new SwordFormDef("tree_of_the_wellspring", "Tree of the Wellspring", "孕育生命之泉的巨树", 24, 26, SwordFamily.WorldTree, SwordSource.Merchant, 108, true),
            new SwordFormDef("tree_that_holds_the_world", "Tree That Holds the World", "撑起世界之树", 27, 29, SwordFamily.WorldTree, SwordSource.Merchant, 109, true),
            new SwordFormDef("yggdrasil", "Yggdrasil, the World Tree", "世界树：尤克特拉希尔", 30, 99, SwordFamily.WorldTree, SwordSource.Merchant, 110, true),
            new SwordFormDef("kelp_wrapped_blade_shard", "Kelp-Wrapped Blade Shard", "缠海带的断刃", 0, 2, SwordFamily.Fishblade, SwordSource.Merchant, 200, true),
            new SwordFormDef("cuttlebone_knife", "Cuttlebone Knife", "墨鱼骨刀", 3, 5, SwordFamily.Fishblade, SwordSource.Merchant, 201, true),
            new SwordFormDef("crab_shell_sawblade", "Crab-Shell Sawblade", "蟹壳锯剑", 6, 8, SwordFamily.Fishblade, SwordSource.Merchant, 202, true),
            new SwordFormDef("frozen_tuna", "Frozen Tuna", "冷冻金枪鱼", 9, 11, SwordFamily.Fishblade, SwordSource.Merchant, 203, true),
            new SwordFormDef("fish_skewer", "Fish Skewer", "鱼肉串", 12, 14, SwordFamily.Fishblade, SwordSource.Merchant, 204, true),
            new SwordFormDef("grilled_fish_skewer", "Grilled Fish Skewer", "烤鱼串", 15, 17, SwordFamily.Fishblade, SwordSource.Merchant, 205, true),
            new SwordFormDef("pufferfish_mace", "Pufferfish Mace", "河豚钉锤", 18, 20, SwordFamily.Fishblade, SwordSource.Merchant, 206, true),
            new SwordFormDef("coral_altar_blade", "Coral Altar Blade", "珊瑚祭坛剑", 21, 23, SwordFamily.Fishblade, SwordSource.Merchant, 207, true),
            new SwordFormDef("whale_jawblade", "Whale Jawblade", "鲸颚之刃", 24, 26, SwordFamily.Fishblade, SwordSource.Merchant, 208, true),
            new SwordFormDef("kraken_tentacle", "Kraken Tentacle", "克拉肯的触腕", 27, 29, SwordFamily.Fishblade, SwordSource.Merchant, 209, true),
            new SwordFormDef("leviathans_fang", "Leviathan's Fang", "利维坦之牙", 30, 99, SwordFamily.Fishblade, SwordSource.Merchant, 210, true),
            new SwordFormDef("rusty_coffin_nail", "Rusty Coffin Nail", "生锈的棺材钉", 0, 2, SwordFamily.Funerary, SwordSource.Merchant, 3000, true),
            new SwordFormDef("shroud_wrapped_grave_knife", "Shroud-Wrapped Grave Knife", "裹尸布缠刃", 3, 5, SwordFamily.Funerary, SwordSource.Merchant, 3001, true),
            new SwordFormDef("gravediggers_shovel", "Gravedigger's Shovel", "掘墓人的铲子", 6, 8, SwordFamily.Funerary, SwordSource.Merchant, 3002, true),
            new SwordFormDef("broken_tombstone_greatsword", "Broken Tombstone Greatsword", "断碑巨剑", 9, 11, SwordFamily.Funerary, SwordSource.Merchant, 3003, true),
            new SwordFormDef("coffin_lid_greatsword", "Coffin-Lid Greatsword", "棺盖巨剑", 12, 14, SwordFamily.Funerary, SwordSource.Merchant, 3004, true),
            new SwordFormDef("bell_that_wakes_the_dead", "Bell That Wakes the Dead", "唤醒亡者的钟", 15, 17, SwordFamily.Funerary, SwordSource.Merchant, 3005, true),
            new SwordFormDef("torch_of_wandering_souls", "Torch of Wandering Souls", "照引亡魂的火炬", 18, 20, SwordFamily.Funerary, SwordSource.Merchant, 3006, true),
            new SwordFormDef("gravekeepers_scythe", "Gravekeeper's Scythe", "守墓人的镰刀", 21, 23, SwordFamily.Funerary, SwordSource.Merchant, 3007, true),
            new SwordFormDef("uprooted_grave", "Uprooted Grave", "连根拔起的坟墓", 24, 26, SwordFamily.Funerary, SwordSource.Merchant, 3008, true),
            new SwordFormDef("graveyard_of_the_dead", "Graveyard of the Dead", "亡者的墓园", 27, 29, SwordFamily.Funerary, SwordSource.Merchant, 3009, true),
            new SwordFormDef("key_to_the_underworld", "Key to the Underworld", "冥界之钥", 30, 99, SwordFamily.Funerary, SwordSource.Merchant, 3010, true),
        };

        private static readonly Dictionary<string, SwordFormDef> ById;
        private static readonly List<SwordFormDef>[] ByFamily;
        static SwordForms()
        {
            ById = new Dictionary<string, SwordFormDef>(All.Length);
            ByFamily = new List<SwordFormDef>[32];
            for (int i = 0; i < ByFamily.Length; i++) ByFamily[i] = new List<SwordFormDef>();
            for (int i = 0; i < All.Length; i++)
            {
                ById[All[i].Id] = All[i];
                ByFamily[(int)All[i].Family].Add(All[i]);
            }
        }

        public static SwordFormDef Get(string id) => ById.TryGetValue(id, out var d) ? d : null;

        /// <summary>Resolve the visual form for a sword from PeakLevel + family/lane/source.</summary>
        public static SwordFormDef Resolve(int peakLevel, SwordFamily family, SwordSource source, DeliveryLane lane, int familyBranch)
        {
            int lv = peakLevel < 0 ? 0 : peakLevel;
            SwordFamily fam = family;
            if (source == SwordSource.Delivered)
            {
                if (lv < 9) fam = SwordFamily.Basic;
                else if (lv < 15)
                {
                    if (lane == DeliveryLane.CitadelHoly) fam = SwordFamily.LaneCitadelHoly;
                    else if (lane == DeliveryLane.SawDragon) fam = SwordFamily.LaneSawDragon;
                    else fam = SwordFamily.LaneRuneSplit;
                }
                else
                {
                    // +15+: lane + 50/50 branch
                    if (lane == DeliveryLane.CitadelHoly) fam = familyBranch == 0 ? SwordFamily.Citadel : SwordFamily.Holy;
                    else if (lane == DeliveryLane.SawDragon) fam = familyBranch == 0 ? SwordFamily.Sawblade : SwordFamily.Dragonfang;
                    else fam = familyBranch == 0 ? SwordFamily.Runeblade : SwordFamily.Splitblade;
                    // If family already locked on the sword, prefer it
                    if (family >= SwordFamily.Citadel && family <= SwordFamily.Splitblade) fam = family;
                }
            }
            else
            {
                // Merchant lines keep their family from purchase
                if (family < SwordFamily.WorldTree) fam = SwordFamily.WorldTree;
                else fam = family;
            }
            var list = ByFamily[(int)fam];
            SwordFormDef best = null;
            for (int i = 0; i < list.Count; i++)
            {
                var f = list[i];
                if (lv >= f.GradeMin && lv <= f.GradeMax) return f;
                if (lv >= f.GradeMin) best = f;
            }
            return best ?? (list.Count > 0 ? list[0] : All[0]);
        }

        public static DeliveryLane LaneForFamily(SwordFamily fam)
        {
            if (fam == SwordFamily.Citadel || fam == SwordFamily.Holy || fam == SwordFamily.LaneCitadelHoly) return DeliveryLane.CitadelHoly;
            if (fam == SwordFamily.Sawblade || fam == SwordFamily.Dragonfang || fam == SwordFamily.LaneSawDragon) return DeliveryLane.SawDragon;
            if (fam == SwordFamily.Runeblade || fam == SwordFamily.Splitblade || fam == SwordFamily.LaneRuneSplit) return DeliveryLane.RuneSplit;
            return DeliveryLane.None;
        }

        public static int BaseValueForSource(SwordSource source) => source == SwordSource.Merchant ? 640 : 320;
        public static int FormCount => All.Length;
    }
}
