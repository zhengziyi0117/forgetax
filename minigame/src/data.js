'use strict';

// 铁匠造剑铺 — ForgeTax (铸剑纳贡) 核心数值与遗物配置
// 数值已与 docs/forgetax_data.md（源自 forgetax.tools / forgetax.net）逐项核实对齐

const BASE_SWORD_VALUE = 320;
const BASE_VALUE_MULT = 1.5;
const ROYAL_SEAL_VALUE_MULT = 1.56;
const GREAT_SUCCESS_MULT = 2.5; // 大成功直接将当前剑值 ×2.5（比两次成功的 ×2.25 永久多出 2.5/2.25 倍）
const MAX_RELIC_SLOTS = 8;
const MAX_DRAGON_RAGE = 3;
const CONTRACT_DAYS = 24;
const BASE_FRENZY_PIPS = 10;
const BASE_FRENZY_DURATION = 4.0;
const BASE_PREHEAT_STRIKES = 3;
const DRAGON_BOSS_MAX_HP = 4000;
const PLAYER_BOSS_MAX_HP = 1000;

// 1000 签牌五态精确常量表（+0 ~ +30 共 31 行，逐行求和严格 = 1000；+30 保留原作 147/26 舍入）
const BASE_TICKET_TABLE = [
  { shatter: 0,   damage: 143, maintain: 238, success: 524, great: 95 }, // +0  (0.0%)
  { shatter: 18,  damage: 140, maintain: 234, success: 514, great: 94 }, // +1  (1.8%)
  { shatter: 59,  damage: 134, maintain: 224, success: 493, great: 90 }, // +2  (5.9%)
  { shatter: 129, damage: 125, maintain: 207, success: 456, great: 83 }, // +3  (12.9%)
  { shatter: 248, damage: 107, maintain: 179, success: 394, great: 72 }, // +4  (24.8%)
  { shatter: 297, damage: 101, maintain: 167, success: 368, great: 67 }, // +5  (29.7%)
  { shatter: 347, damage: 93,  maintain: 156, success: 342, great: 62 }, // +6  (34.7%)
  { shatter: 383, damage: 88,  maintain: 147, success: 323, great: 59 }, // +7  (38.3%)
  { shatter: 418, damage: 83,  maintain: 139, success: 305, great: 55 }, // +8  (41.8%)
  { shatter: 443, damage: 79,  maintain: 133, success: 292, great: 53 }, // +9  (44.3%)
  { shatter: 467, damage: 76,  maintain: 127, success: 279, great: 51 }, // +10 (46.7%)
  { shatter: 491, damage: 73,  maintain: 121, success: 267, great: 48 }, // +11 (49.1%)
  { shatter: 505, damage: 71,  maintain: 118, success: 259, great: 47 }, // +12 (50.5%)
  { shatter: 519, damage: 69,  maintain: 114, success: 252, great: 46 }, // +13 (51.9%)
  { shatter: 532, damage: 67,  maintain: 111, success: 245, great: 45 }, // +14 (53.2%)
  { shatter: 545, damage: 65,  maintain: 109, success: 238, great: 43 }, // +15 (54.5%)
  { shatter: 558, damage: 63,  maintain: 105, success: 232, great: 42 }, // +16 (55.8%)
  { shatter: 576, damage: 61,  maintain: 101, success: 222, great: 40 }, // +17 (57.6%)
  { shatter: 594, damage: 58,  maintain: 97,  success: 213, great: 38 }, // +18 (59.4%)
  { shatter: 612, damage: 56,  maintain: 92,  success: 203, great: 37 }, // +19 (61.2%)
  { shatter: 630, damage: 53,  maintain: 88,  success: 194, great: 35 }, // +20 (63.0%)
  { shatter: 639, damage: 52,  maintain: 86,  success: 189, great: 34 }, // +21 (63.9%)
  { shatter: 648, damage: 50,  maintain: 84,  success: 184, great: 34 }, // +22 (64.8%)
  { shatter: 657, damage: 49,  maintain: 82,  success: 179, great: 33 }, // +23 (65.7%)
  { shatter: 666, damage: 48,  maintain: 79,  success: 175, great: 32 }, // +24 (66.6%)
  { shatter: 675, damage: 47,  maintain: 77,  success: 170, great: 31 }, // +25 (67.5%)
  { shatter: 684, damage: 45,  maintain: 75,  success: 166, great: 30 }, // +26 (68.4%)
  { shatter: 693, damage: 44,  maintain: 73,  success: 161, great: 29 }, // +27 (69.3%)
  { shatter: 702, damage: 43,  maintain: 71,  success: 156, great: 28 }, // +28 (70.2%)
  { shatter: 711, damage: 41,  maintain: 69,  success: 151, great: 28 }, // +29 (71.1%)
  { shatter: 720, damage: 40,  maintain: 67,  success: 147, great: 26 }  // +30 (72.0%)
];

// 入神 / 预热免碎时的基础 1000 签（3:5:11:2 比例）
const ZERO_SHATTER_TICKETS = { shatter: 0, damage: 143, maintain: 238, success: 524, great: 95 };

function getBaseTickets(level) {
  const lv = Math.max(0, Math.floor(level || 0));
  if (lv < BASE_TICKET_TABLE.length) {
    const row = BASE_TICKET_TABLE[lv];
    return {
      shatter: row.shatter,
      damage: row.damage,
      maintain: row.maintain,
      success: row.success,
      great: row.great
    };
  }
  // 无尽模式 +31 及以上：按 3:5:11:2 比例分配剩余签，破坏率缓升至上限 850
  const extra = lv - 30;
  const shatter = Math.min(850, Math.round(720 + extra * 5));
  const rem = 1000 - shatter;
  const damage = Math.floor(rem * 3 / 21);
  const maintain = Math.floor(rem * 5 / 21);
  const success = Math.floor(rem * 11 / 21);
  const great = rem - damage - maintain - success;
  return { shatter, damage, maintain, success, great };
}

// 24 天巨龙契约每日贡额精确常量表（Day 1=1,800 / Day 8=13,200 / Day 16=400,000 / Day 24=4,000,000）
const DAILY_TRIBUTES = [
  1800,    // Day 1
  2100,    // Day 2
  2600,    // Day 3 (幽灵商人)
  3350,    // Day 4
  4350,    // Day 5
  5700,    // Day 6 (幽灵商人)
  8700,    // Day 7
  13200,   // Day 8 (检查点①)
  21000,   // Day 9 (幽灵商人)
  32000,   // Day 10
  49000,   // Day 11
  75000,   // Day 12 (幽灵商人)
  115000,  // Day 13
  175000,  // Day 14
  265000,  // Day 15 (幽灵商人)
  400000,  // Day 16 (检查点②)
  580000,  // Day 17
  800000,  // Day 18 (幽灵商人)
  1100000, // Day 19
  1450000, // Day 20
  1900000, // Day 21 (幽灵商人)
  2450000, // Day 22
  3150000, // Day 23
  4000000  // Day 24 (最终纳贡 -> 屠龙战)
];

function getTributeTarget(day) {
  const d = Math.max(1, Math.floor(day || 1));
  if (d <= DAILY_TRIBUTES.length) return DAILY_TRIBUTES[d - 1];
  // 无尽模式（第25天起每日 ×1.30）
  return Math.round(4000000 * Math.pow(1.30, d - 24));
}

function getBossAttackPower(swordValue) {
  const v = Math.max(BASE_SWORD_VALUE, Number(swordValue) || BASE_SWORD_VALUE);
  return Math.max(15, Math.round(Math.sqrt(v / BASE_SWORD_VALUE) * 1.91));
}

function getSwordVisualTier(level) {
  const lv = Math.max(0, Math.floor(level || 0));
  if (lv >= 30) return { title: '弑龙终极剑', color: '#fde047', glow: '#f59e0b', bladeA: '#fef08a', bladeB: '#f59e0b', ultimate: true };
  if (lv >= 25) return { title: '破界圣剑',   color: '#fb7185', glow: '#e11d48', bladeA: '#ffe4e6', bladeB: '#f43f5e', ultimate: false };
  if (lv >= 20) return { title: '镇岳神剑',   color: '#f472b6', glow: '#db2777', bladeA: '#fce7f3', bladeB: '#ec4899', ultimate: false };
  if (lv >= 15) return { title: '赤霄灵剑',   color: '#fbbf24', glow: '#d97706', bladeA: '#fef3c7', bladeB: '#f59e0b', ultimate: false };
  if (lv >= 10) return { title: '寒光名剑',   color: '#c084fc', glow: '#9333ea', bladeA: '#f3e8ff', bladeB: '#a855f7', ultimate: false };
  if (lv >= 6)  return { title: '玄铁利剑',   color: '#38bdf8', glow: '#0284c7', bladeA: '#e0f2fe', bladeB: '#38bdf8', ultimate: false };
  if (lv >= 3)  return { title: '百炼钢剑',   color: '#60a5fa', glow: '#2563eb', bladeA: '#dbeafe', bladeB: '#60a5fa', ultimate: false };
  if (lv >= 1)  return { title: '锻铁剑',     color: '#cbd5e1', glow: '#64748b', bladeA: '#f1f5f9', bladeB: '#94a3b8', ultimate: false };
  return { title: '粗铁剑胚', color: '#9ca3af', glow: '#4b5563', bladeA: '#d1d5db', bladeB: '#6b7280', ultimate: false };
}

// 稀有度只有三档：普通 / 稀有 / 传说
const RARITIES = {
  common:    { label: '普通', color: '#cbd5e1' },
  rare:      { label: '稀有', color: '#38bdf8' },
  legendary: { label: '传说', color: '#facc15' }
};

const ARCHETYPES = {
  damage:  { name: '损伤流', color: '#fb923c' },
  shield:  { name: '保碎流', color: '#38bdf8' },
  fallback:{ name: '兜底流', color: '#c084fc' },
  frenzy:  { name: '入神流', color: '#facc15' },
  econ:    { name: '复制经济', color: '#34d399' }
};

// 5 大流派 × 4 件 = 20 件构筑遗物（售卖机只收实体剑作为剑币！）
const RELICS = [
  // 损伤流
  {
    id: 'cracked_joint',
    name: '开裂的接合片',
    archetype: 'damage',
    rarity: 'rare',
    costSwords: 1,
    icon: '裂',
    shortDesc: '损伤降破坏率15%(上限60%)',
    desc: '当前剑每受1次损伤，其破坏率相对降低15%（最高4层共-60%）。'
  },
  {
    id: 'giant_spine',
    name: '巨人脊骨',
    archetype: 'damage',
    rarity: 'legendary',
    costSwords: 2,
    icon: '脊',
    shortDesc: '每2次损伤存1盾免碎转损伤',
    desc: '每累计触发2次损伤，储存1层脊骨盾（上限3层），抵挡下次破坏并转为损伤。'
  },
  {
    id: 'split_crown',
    name: '裂冠',
    archetype: 'damage',
    rarity: 'rare',
    costSwords: 1,
    icon: '冠',
    shortDesc: '损伤返还50%基础价值金币',
    desc: '锻打触发损伤掉级时，立即返还该剑基础价值50%的金币。'
  },
  {
    id: 'pain_temper',
    name: '败王玉玺',
    archetype: 'damage',
    rarity: 'rare',
    costSwords: 1,
    icon: '玺',
    shortDesc: '损伤后下锤大成功+120签',
    desc: '剑胚触发损伤后，该剑下一锤大成功签牌+120（+12.0%）。'
  },

  // 保碎流
  {
    id: 'unyielding_stone',
    name: '不倒基石',
    archetype: 'shield',
    rarity: 'legendary',
    costSwords: 2,
    icon: '基',
    shortDesc: '每把新剑首次破坏转维持',
    desc: '每把剑首次触发破坏时，强制免碎并转为维持。'
  },
  {
    id: 'wire_sheath',
    name: '铁丝缠鞘',
    archetype: 'shield',
    rarity: 'rare',
    costSwords: 2,
    icon: '鞘',
    shortDesc: '每日首碎抵消并+1级',
    desc: '每天首次触发破坏被完全抵消，并使该剑逆势强化+1级。'
  },
  {
    id: 'ember_armor',
    name: '余烬护甲',
    archetype: 'shield',
    rarity: 'common',
    costSwords: 1,
    icon: '烬',
    shortDesc: '熔炉预热免碎+2锤(共5锤)',
    desc: '熔炉预热提供的免碎保护从前3锤提升至前5锤。'
  },
  {
    id: 'steady_anvil',
    name: '黑色绳结',
    archetype: 'shield',
    rarity: 'common',
    costSwords: 1,
    icon: '结',
    shortDesc: '基础破坏签牌-60转维持',
    desc: '所有锻打的基础破坏签牌-60（-6.0%），转移至维持。'
  },

  // 兜底流
  {
    id: 'undertaker_chalice',
    name: '送葬人的圣杯',
    archetype: 'fallback',
    rarity: 'rare',
    costSwords: 2,
    icon: '杯',
    shortDesc: '碎剑30%峰值价值计入贡额',
    desc: '剑碎裂时，将其历史最高价值的30%直接计入今日纳贡额度。'
  },
  {
    id: 'broken_excalibur',
    name: '折断的圣剑',
    archetype: 'fallback',
    rarity: 'rare',
    costSwords: 2,
    icon: '圣',
    shortDesc: '碎剑40%等级继承给下把新剑',
    desc: '剑碎裂时，将其40%强化等级（至少+1）继承给下一把未敲新剑。'
  },
  {
    id: 'ash_tax',
    name: '灰烬税契',
    archetype: 'fallback',
    rarity: 'common',
    costSwords: 1,
    icon: '契',
    shortDesc: '碎剑获20%峰值价值金币',
    desc: '剑碎裂时，获得该剑历史最高价值20%的金币补偿。'
  },
  {
    id: 'smith_will',
    name: '铁匠遗嘱',
    archetype: 'fallback',
    rarity: 'common',
    costSwords: 1,
    icon: '嘱',
    shortDesc: '缺口≤15%免怒气(局限2次)',
    desc: '摇铃交贡时若缺口不超过15%，免除本次巨龙怒气（每局最多2次）。'
  },

  // 入神流
  {
    id: 'zealot_bellows',
    name: '余烬吊坠',
    archetype: 'frenzy',
    rarity: 'rare',
    costSwords: 2,
    icon: '坠',
    shortDesc: '入神充能减2锤(8锤触发)',
    desc: '入神槽所需充能锤数由10锤降至8锤。'
  },
  {
    id: 'focus_censer',
    name: '玻璃沙漏',
    archetype: 'frenzy',
    rarity: 'rare',
    costSwords: 1,
    icon: '漏',
    shortDesc: '入神时长+1.5秒(共5.5秒)',
    desc: '入神狂敲持续时间从4.0秒延长至5.5秒。'
  },
  {
    id: 'swift_arm',
    name: '完美魔力核',
    archetype: 'frenzy',
    rarity: 'legendary',
    costSwords: 1,
    icon: '核',
    shortDesc: '入神期间大成功+100签',
    desc: '入神状态期间，大成功签牌+100（+10.0%）。'
  },
  {
    id: 'star_hammer',
    name: '铃铛项圈',
    archetype: 'frenzy',
    rarity: 'rare',
    costSwords: 1,
    icon: '铃',
    shortDesc: '入神无损伤结束时+1级',
    desc: '入神结束时，若期间未触发任何损伤，该剑额外+1级。'
  },

  // 复制与经济流
  {
    id: 'twin_seal',
    name: '双生印',
    archetype: 'econ',
    rarity: 'legendary',
    costSwords: 2,
    icon: '双',
    shortDesc: '6%概率复制同级剑(日限2)',
    desc: '每次锻打有6%概率在剑架复制一把同等级的剑（每日最多2次）。'
  },
  {
    id: 'royal_seal',
    name: '双重绳结',
    archetype: 'econ',
    rarity: 'legendary',
    costSwords: 2,
    icon: '印',
    shortDesc: '每级价值倍率×1.5→×1.56',
    desc: '每升1级的剑价值倍率从×1.5提升至×1.56，高阶复利翻倍。'
  },
  {
    id: 'gilded_hilt',
    name: '鎏金剑柄',
    archetype: 'econ',
    rarity: 'common',
    costSwords: 1,
    icon: '柄',
    shortDesc: '晨间新剑基础价值+50%',
    desc: '每天早上送来的基础剑胚基础价值+50%（320G→480G）。'
  },
  {
    id: 'greed_scale',
    name: '贪婪天平',
    archetype: 'econ',
    rarity: 'common',
    costSwords: 1,
    icon: '秤',
    shortDesc: '贡台结算金币收益+40%',
    desc: '摇响贡铃结算上交的剑时，转化获得的金币额外+40%。'
  }
];

const RELIC_MAP = {};
for (let i = 0; i < RELICS.length; i++) {
  RELIC_MAP[RELICS[i].id] = RELICS[i];
}

// 幽灵商人商品（每3天出现：Day 3, 6, 9...，定价按当日贡额比例向上取整到 10G）
const GHOST_ITEMS = [
  {
    id: 'dragon_scale',
    name: '裂开的龙鳞',
    icon: '鳞',
    tributeRate: 0.30,
    minPrice: 500,
    stock: 2,
    desc: '碎剑时抵挡1次破坏并完整保留当前剑身。'
  },
  {
    id: 'regret_clock',
    name: '悔恨的发条',
    icon: '钟',
    tributeRate: 0.85,
    minPrice: 1500,
    stock: 2,
    desc: '回溯上一锤结果（可撤回碎剑或损伤掉级）。'
  },
  {
    id: 'cool_stardust',
    name: '冷却的星屑',
    icon: '尘',
    tributeRate: 0.45,
    minPrice: 720,
    stock: 2,
    desc: '立即为当前剑充能+5格入神槽。'
  },
  {
    id: 'iron_blank',
    name: '黑铁剑胚',
    icon: '胚',
    tributeRate: 0.40,
    minPrice: 700,
    stock: 2,
    desc: '立即向剑架补充1把 +0 基础剑（可用于换遗物或锻造）。'
  },
  {
    id: 'refined_blank',
    name: '百炼剑胚',
    icon: '炼',
    tributeRate: 0.90,
    minPrice: 1600,
    stock: 1,
    desc: '立即向剑架补充1把 +3 强化剑，省去前期风险。'
  }
];

function getGhostItemPrice(item, day) {
  const tribute = getTributeTarget(day);
  const raw = Math.max(item.minPrice, tribute * item.tributeRate);
  return Math.ceil(raw / 10) * 10;
}

function formatGold(n) {
  const v = Math.floor(Number(n) || 0);
  if (v >= 100000000) return (v / 100000000).toFixed(2).replace(/.?0+$/, '') + '亿';
  if (v >= 1000000) return (v / 10000).toFixed(1).replace(/.0$/, '') + '万';
  return v.toLocaleString('en-US');
}

function formatPct(tickets) {
  return (tickets / 10).toFixed(1) + '%';
}

module.exports = {
  BASE_SWORD_VALUE,
  BASE_VALUE_MULT,
  ROYAL_SEAL_VALUE_MULT,
  GREAT_SUCCESS_MULT,
  MAX_RELIC_SLOTS,
  MAX_DRAGON_RAGE,
  CONTRACT_DAYS,
  BASE_FRENZY_PIPS,
  BASE_FRENZY_DURATION,
  BASE_PREHEAT_STRIKES,
  DRAGON_BOSS_MAX_HP,
  PLAYER_BOSS_MAX_HP,
  BASE_TICKET_TABLE,
  ZERO_SHATTER_TICKETS,
  DAILY_TRIBUTES,
  RARITIES,
  ARCHETYPES,
  RELICS,
  RELIC_MAP,
  GHOST_ITEMS,
  getBaseTickets,
  getTributeTarget,
  getBossAttackPower,
  getSwordVisualTier,
  getGhostItemPrice,
  formatGold,
  formatPct
};
