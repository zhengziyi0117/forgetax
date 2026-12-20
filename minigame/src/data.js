'use strict';

// 十二名剑 + 粗铁坯（共 0~12 阶）
const SWORDS = [
  {
    tier: 0,
    id: 'raw_iron',
    name: '粗铁坯',
    title: '初入炉火',
    rarity: '坯',
    rarityColor: '#8d8780',
    basePrice: 0,
    baseSuccess: 0.98,
    baseShatter: 0.0,
    gaugeSpeed: 0.72,
    blade: {
      length: 138,
      width: 24,
      taper: 0.22,
      fuller: false,
      guard: 'none',
      primary: '#6e6a65',
      edge: '#9b958e',
      accent: '#544e48',
      glow: '#ff7b3b'
    },
    lore: '未经锻打的矿铁粗坯，唯有鼓风催火、百锤千炼，方能初见剑骨。'
  },
  {
    tier: 1,
    id: 'fantie',
    name: '凡铁剑',
    title: '初开锋刃',
    rarity: '凡',
    rarityColor: '#b7b1a6',
    basePrice: 28,
    baseSuccess: 0.90,
    baseShatter: 0.0,
    gaugeSpeed: 0.78,
    blade: {
      length: 158,
      width: 18,
      taper: 0.35,
      fuller: true,
      guard: 'bar',
      primary: '#9aa0a6',
      edge: '#dde2e7',
      accent: '#7a5a3a',
      glow: '#c9d1d9'
    },
    lore: '寻常江湖客随身佩剑，虽无灵韵，却已具直刃双锋之形。'
  },
  {
    tier: 2,
    id: 'bailian',
    name: '百炼钢剑',
    title: '折锻百回',
    rarity: '凡',
    rarityColor: '#c9c1b2',
    basePrice: 68,
    baseSuccess: 0.80,
    baseShatter: 0.10,
    gaugeSpeed: 0.86,
    blade: {
      length: 166,
      width: 19,
      taper: 0.38,
      fuller: true,
      guard: 'classic',
      primary: '#adb7c2',
      edge: '#eef4fa',
      accent: '#b48a4e',
      glow: '#d6e4f0'
    },
    lore: '反复折叠锻打百余次，去芜存菁，剑身隐现流水锻纹。'
  },
  {
    tier: 3,
    id: 'qingming',
    name: '青冥剑',
    title: '寒霜映月',
    rarity: '良',
    rarityColor: '#5ad1a4',
    basePrice: 155,
    baseSuccess: 0.73,
    baseShatter: 0.16,
    gaugeSpeed: 0.94,
    blade: {
      length: 174,
      width: 18,
      taper: 0.42,
      fuller: true,
      guard: 'wing',
      primary: '#4e8f84',
      edge: '#b8f7e4',
      accent: '#37b88d',
      glow: '#4ff0be'
    },
    lore: '剑气清寒如秋水长天，挥动间似有青霜落于松梢。'
  },
  {
    tier: 4,
    id: 'chengying',
    name: '承影剑',
    title: '有影无形',
    rarity: '良',
    rarityColor: '#69b8ff',
    basePrice: 330,
    baseSuccess: 0.67,
    baseShatter: 0.21,
    gaugeSpeed: 1.02,
    blade: {
      length: 178,
      width: 16,
      taper: 0.48,
      fuller: true,
      guard: 'lotus',
      primary: '#536d91',
      edge: '#c8e4ff',
      accent: '#8bc3ff',
      glow: '#62b3ff'
    },
    lore: '平旦黄昏之际，北面察之，淡炎若有物存，莫识其状。'
  },
  {
    tier: 5,
    id: 'yuchang',
    name: '鱼肠剑',
    title: '逆鳞绝刺',
    rarity: '精',
    rarityColor: '#7ca2ff',
    basePrice: 680,
    baseSuccess: 0.61,
    baseShatter: 0.26,
    gaugeSpeed: 1.10,
    blade: {
      length: 152,
      width: 15,
      taper: 0.56,
      fuller: true,
      guard: 'fang',
      primary: '#5e658f',
      edge: '#dce1ff',
      accent: '#9c86ff',
      glow: '#889cff'
    },
    lore: '欧冶子铸之勇绝之剑，短小精悍而锋不可挡，纹如鱼肠逆生。'
  },
  {
    tier: 6,
    id: 'chunjun',
    name: '纯钧剑',
    title: '尊贵无双',
    rarity: '精',
    rarityColor: '#b58cff',
    basePrice: 1380,
    baseSuccess: 0.56,
    baseShatter: 0.30,
    gaugeSpeed: 1.18,
    blade: {
      length: 180,
      width: 19,
      taper: 0.42,
      fuller: true,
      guard: 'cloud',
      primary: '#8e78b8',
      edge: '#f0e6ff',
      accent: '#e2bd6b',
      glow: '#c29bff'
    },
    lore: '观其釽，烂如列星之行；观其光，浑浑如水之溢于塘。'
  },
  {
    tier: 7,
    id: 'zhanlu',
    name: '湛卢剑',
    title: '仁道天下',
    rarity: '珍',
    rarityColor: '#d989ff',
    basePrice: 2750,
    baseSuccess: 0.51,
    baseShatter: 0.34,
    gaugeSpeed: 1.25,
    blade: {
      length: 184,
      width: 20,
      taper: 0.40,
      fuller: true,
      guard: 'classic',
      primary: '#3c4559',
      edge: '#cfdcf5',
      accent: '#6ad2ff',
      glow: '#78baff'
    },
    lore: '五金之英，太阳之精，湛湛然如黑色深潭，乃天下第一仁剑。'
  },
  {
    tier: 8,
    id: 'juque',
    name: '巨阙剑',
    title: '重锋破甲',
    rarity: '珍',
    rarityColor: '#ff9d5c',
    basePrice: 5300,
    baseSuccess: 0.47,
    baseShatter: 0.38,
    gaugeSpeed: 1.32,
    blade: {
      length: 186,
      width: 27,
      taper: 0.28,
      fuller: true,
      guard: 'heavy',
      primary: '#8c6d58',
      edge: '#ffe2c7',
      accent: '#f29f4b',
      glow: '#ff9947'
    },
    lore: '剑身厚重阔大，钝而能断铜釜，以泰山压顶之势破尽万甲。'
  },
  {
    tier: 9,
    id: 'chixiao',
    name: '赤霄剑',
    title: '帝道赤焰',
    rarity: '绝',
    rarityColor: '#ff6659',
    basePrice: 10200,
    baseSuccess: 0.43,
    baseShatter: 0.42,
    gaugeSpeed: 1.40,
    blade: {
      length: 188,
      width: 21,
      taper: 0.42,
      fuller: true,
      guard: 'dragon',
      primary: '#a8332c',
      edge: '#ffd4b8',
      accent: '#ffbe4f',
      glow: '#ff5138'
    },
    lore: '饰有七彩珠、九华玉之寒光神剑，斩白蛇而开帝业，焰芒如虹。'
  },
  {
    tier: 10,
    id: 'longyuan',
    name: '龙渊剑',
    title: '诚信高洁',
    rarity: '绝',
    rarityColor: '#ff7d66',
    basePrice: 19500,
    baseSuccess: 0.39,
    baseShatter: 0.45,
    gaugeSpeed: 1.47,
    blade: {
      length: 190,
      width: 21,
      taper: 0.44,
      fuller: true,
      guard: 'dragon',
      primary: '#2c6b78',
      edge: '#d2fbff',
      accent: '#5ce3e8',
      glow: '#3ce8f5'
    },
    lore: '俯视剑身，如同登高山而下望深渊，飘渺而深邃，仿佛有巨龙盘卧。'
  },
  {
    tier: 11,
    id: 'ganjiang',
    name: '干将莫邪',
    title: '双魂挚情',
    rarity: '神',
    rarityColor: '#ffd452',
    basePrice: 36000,
    baseSuccess: 0.35,
    baseShatter: 0.48,
    gaugeSpeed: 1.54,
    blade: {
      length: 192,
      width: 20,
      taper: 0.45,
      fuller: true,
      guard: 'twin',
      primary: '#c96f32',
      edge: '#fff2cc',
      accent: '#78e6ff',
      glow: '#ffb84d',
      dualAura: '#57d8ff'
    },
    lore: '采五山之铁精、六合之金英，阴阳双剑共鸣，龟文漫理浑然天成。'
  },
  {
    tier: 12,
    id: 'xuanyuan',
    name: '轩辕剑',
    title: '圣道至尊',
    rarity: '神',
    rarityColor: '#ffe066',
    basePrice: 72000,
    baseSuccess: 0.32,
    baseShatter: 0.50,
    gaugeSpeed: 1.60,
    blade: {
      length: 196,
      width: 23,
      taper: 0.40,
      fuller: true,
      guard: 'imperial',
      primary: '#d4a337',
      edge: '#fffbe0',
      accent: '#ffdf6b',
      glow: '#ffe45e',
      imperial: true
    },
    lore: '一面刻日月星辰，一面刻山川草木。圣道之剑，铸成之日天地震鸣。'
  }
];

// 锻造精通（永久升级）
const UPGRADES = [
  {
    id: 'bellowsPower',
    name: '鼓风增效',
    icon: '风',
    desc: '每次鼓风额外升温 +3°C',
    maxLevel: 8,
    baseCost: 45,
    costMult: 1.75
  },
  {
    id: 'goldenWidth',
    name: '黄金区扩大',
    icon: '准',
    desc: '节奏条黄金区加宽 +2.5%',
    maxLevel: 8,
    baseCost: 60,
    costMult: 1.85
  },
  {
    id: 'heatRetention',
    name: '炉温保温',
    icon: '炉',
    desc: '炉火降温速度降低 9%',
    maxLevel: 8,
    baseCost: 55,
    costMult: 1.78
  },
  {
    id: 'hammerMastery',
    name: '锤艺精进',
    icon: '锤',
    desc: '成功率 +2%，碎裂率 -1.5%',
    maxLevel: 10,
    baseCost: 85,
    costMult: 1.9
  },
  {
    id: 'merchantCraft',
    name: '商道议价',
    icon: '商',
    desc: '名剑售价与委托赏金 +14%',
    maxLevel: 10,
    baseCost: 70,
    costMult: 1.82
  },
  {
    id: 'tranceCharge',
    name: '入神蓄能',
    icon: '神',
    desc: '入神蓄力 +18%（4级起+1免碎锤）',
    maxLevel: 6,
    baseCost: 110,
    costMult: 2.0
  }
];

// 遗物架（被动神器，可由幽灵商人或成就获得）
const RELICS = [
  {
    id: 'yandi_core',
    name: '炎帝炉心',
    rarity: '珍',
    color: '#ff7043',
    price: 380,
    desc: '炉温下限保持 25°C，高温成功率额外 +4%',
    effect: { minTemp: 25, hotSuccessBonus: 0.04 }
  },
  {
    id: 'ouye_scroll',
    name: '欧冶残谱',
    rarity: '珍',
    color: '#6ec6ff',
    price: 520,
    desc: '落锤命中黄金区时，额外提供 +5% 成功率',
    effect: { goldenSuccessBonus: 0.05 }
  },
  {
    id: 'ice_quench',
    name: '冰魄淬水',
    rarity: '绝',
    color: '#5ce1e6',
    price: 780,
    desc: '所有阶位碎裂率固定降低 5%',
    effect: { shatterReduce: 0.05 }
  },
  {
    id: 'treasure_tripod',
    name: '聚宝铜鼎',
    rarity: '珍',
    color: '#ffd54f',
    price: 620,
    desc: '所有卖剑与委托收入额外 +22%',
    effect: { goldMult: 0.22 }
  },
  {
    id: 'dragon_bellows',
    name: '龙息风囊',
    rarity: '绝',
    color: '#ff8a65',
    price: 920,
    desc: '鼓风升温 +8°C，且有几率直接触发暴燃',
    effect: { bellowsBonus: 8 }
  },
  {
    id: 'taie_intent',
    name: '太阿剑意',
    rarity: '神',
    color: '#ce93d8',
    price: 1350,
    desc: '入神状态免碎次数 +1，且入神期间售价永久 +15%',
    effect: { tranceExtraHits: 1, goldMult: 0.15 }
  },
  {
    id: 'ghost_token',
    name: '鬼市通行令',
    rarity: '珍',
    color: '#80cbc4',
    price: 460,
    desc: '幽灵商人所有商品享 8 折优惠',
    effect: { ghostDiscount: 0.2 }
  },
  {
    id: 'butian_shard',
    name: '补天石屑',
    rarity: '神',
    color: '#ffe082',
    price: 1680,
    desc: '每天纳贡结算额外获赠 1 枚裂龙鳞',
    effect: { dailyScale: 1 }
  }
];

// 江湖委托模板
const COMMISSION_CLIENTS = [
  { client: '镇远镖局', prefix: '急需配剑' },
  { client: '青城剑派', prefix: '弟子试剑' },
  { client: '江南铸剑山庄', prefix: '求购名刃' },
  { client: '六扇门总捕', prefix: '官府采办' },
  { client: '天机阁秘使', prefix: '隐秘委托' },
  { client: '燕云铁骑', prefix: '军前重赏' },
  { client: '琅琊王府', prefix: '寿辰贺礼' }
];

function getUpgradeCost(upgrade, currentLevel) {
  return Math.round(upgrade.baseCost * Math.pow(upgrade.costMult, currentLevel));
}

function getDailyTribute(day) {
  if (day <= 1) return 90;
  if (day === 2) return 210;
  if (day === 3) return 420;
  return Math.round(420 * Math.pow(1.48, day - 3));
}

module.exports = {
  SWORDS,
  UPGRADES,
  RELICS,
  COMMISSION_CLIENTS,
  getUpgradeCost,
  getDailyTribute
};
