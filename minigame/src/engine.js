'use strict';

const {
  SWORDS,
  UPGRADES,
  RELICS,
  COMMISSION_CLIENTS,
  getUpgradeCost,
  getDailyTribute
} = require('./data');

const SAVE_KEY = 'tiejiang_zaojianpu_save_v1';

class ForgeEngine {
  constructor(opts) {
    const o = opts || {};
    this.platform = o.platform || null;
    this.audio = o.audio || null;
    this.rng = typeof o.rng === 'function' ? o.rng : Math.random;

    this.resetState();
    this.load();
  }

  resetState() {
    this.gold = 35;
    this.scales = 2; // 初始赠送 2 枚裂龙鳞
    this.day = 1;
    this.dayEarned = 0;
    this.dayTribute = getDailyTribute(1);
    this.forgesToday = 0;
    this.totalForged = 0;
    this.totalShattered = 0;
    this.bestTier = 0;

    this.swordTier = 0;
    this.temp = 38; // 0~100°C
    this.gaugePos = 0.25;
    this.gaugeDir = 1;

    this.combo = 0;
    this.tranceGauge = 0; // 0~100
    this.tranceHitsLeft = 0;

    this.upgrades = {};
    for (let i = 0; i < UPGRADES.length; i++) {
      this.upgrades[UPGRADES[i].id] = 0;
    }
    this.relics = [];
    this.codex = {}; // tier -> { count, unlockedDay }
    this.commissions = [];
    this.ghostShop = { day: 0, items: [], open: false };

    this.pendingRescue = null;
    this.adSim = null;
    this.daySummary = null;
    this.activeTab = 'forge';
    this.masterySubTab = 'upgrades';
    this.selectedCodexTier = null;

    // 试剑台状态
    this.trial = {
      selectedTier: 1,
      targets: [],
      halves: [],
      trails: [],
      score: 0,
      combo: 0,
      spawnTimer: 0.4
    };

    // 动效与反馈
    this.particles = [];
    this.floatingTexts = [];
    this.shakeTime = 0;
    this.shakeIntensity = 0;
    this.hitStop = 0;
    this.hammerAnim = 0;
    this.bellowsAnim = 0;
    this.flashAlpha = 0;
    this.flashColor = '#ffd54f';
    this.toast = null;
    this.time = 0;

    this._refreshCommissions(true);
  }

  // ---- 遗物 & 升级计算 ----
  hasRelic(id) {
    return this.relics.indexOf(id) !== -1;
  }

  getUpgradeLevel(id) {
    return this.upgrades[id] || 0;
  }

  getMinTemp() {
    return this.hasRelic('yandi_core') ? 25 : 0;
  }

  getGoldMultiplier() {
    let mult = 1 + this.getUpgradeLevel('merchantCraft') * 0.14;
    if (this.hasRelic('treasure_tripod')) mult += 0.22;
    if (this.hasRelic('taie_intent')) mult += 0.15;
    return mult;
  }

  getSwordPrice(tier) {
    const s = SWORDS[tier];
    if (!s || tier <= 0) return 0;
    return Math.round(s.basePrice * this.getGoldMultiplier());
  }

  getGoldenZone() {
    const baseHalf = 0.13 + this.getUpgradeLevel('goldenWidth') * 0.0125;
    const half = Math.min(0.28, baseHalf);
    const sweetHalf = Math.min(0.065, half * 0.34);
    return {
      start: 0.5 - half,
      end: 0.5 + half,
      sweetStart: 0.5 - sweetHalf,
      sweetEnd: 0.5 + sweetHalf
    };
  }

  getForgeOdds(hitQuality) {
    const tier = this.swordTier;
    const maxTier = SWORDS.length - 1;
    if (tier >= maxTier) {
      return {
        canForge: false,
        nextTier: maxTier,
        successRate: 0,
        shatterRate: 0,
        holdRate: 1,
        currentPrice: this.getSwordPrice(tier),
        nextPrice: this.getSwordPrice(tier),
        inTrance: this.tranceHitsLeft > 0
      };
    }

    const cur = SWORDS[tier];
    const next = SWORDS[tier + 1];
    const tempRatio = Math.max(0, Math.min(1, this.temp / 100));

    // 炉温对成功率的直接影响：低温惩罚，高温大幅加成
    const tempSuccessBonus = (tempRatio - 0.35) * 0.26;
    const masterySuccess = this.getUpgradeLevel('hammerMastery') * 0.02;
    const relicHot = this.hasRelic('yandi_core') && this.temp >= 70 ? 0.04 : 0;
    const qualityBonus =
      hitQuality === 'sweet'
        ? 0.13 + (this.hasRelic('ouye_scroll') ? 0.05 : 0)
        : hitQuality === 'golden'
          ? 0.08 + (this.hasRelic('ouye_scroll') ? 0.05 : 0)
          : 0;
    const tranceBonus = this.tranceHitsLeft > 0 ? 0.12 : 0;

    let successRate = cur.baseSuccess + tempSuccessBonus + masterySuccess + relicHot + qualityBonus + tranceBonus;
    successRate = Math.max(0.08, Math.min(0.99, successRate));

    // 碎裂率：入神或 0~1 阶绝对 0% 碎裂；高炉温也能略微降低冷脆碎裂
    let shatterRate = 0;
    if (this.tranceHitsLeft <= 0 && cur.baseShatter > 0) {
      const masteryReduce = this.getUpgradeLevel('hammerMastery') * 0.015;
      const relicReduce = this.hasRelic('ice_quench') ? 0.05 : 0;
      const tempReduce = tempRatio * 0.06;
      const qualityReduce = hitQuality === 'sweet' ? 0.05 : hitQuality === 'golden' ? 0.03 : 0;
      shatterRate = cur.baseShatter - masteryReduce - relicReduce - tempReduce - qualityReduce;
      shatterRate = Math.max(0.03, Math.min(1 - successRate, shatterRate));
    }

    const holdRate = Math.max(0, 1 - successRate - shatterRate);

    return {
      canForge: true,
      nextTier: next.tier,
      successRate,
      shatterRate,
      holdRate,
      currentPrice: this.getSwordPrice(tier),
      nextPrice: this.getSwordPrice(next.tier),
      inTrance: this.tranceHitsLeft > 0
    };
  }

  // ---- 核心操作：鼓风 & 落锤 ----
  pumpBellows() {
    if (this.pendingRescue || this.adSim || this.daySummary) return false;
    const gain = 14 + this.getUpgradeLevel('bellowsPower') * 3 + (this.hasRelic('dragon_bellows') ? 8 : 0);
    const crit = this.hasRelic('dragon_bellows') && this.rng() < 0.18;
    const totalGain = crit ? gain + 15 : gain;
    this.temp = Math.min(100, this.temp + totalGain);
    this.bellowsAnim = 1.0;

    if (this.audio) this.audio.playBellows();
    if (this.platform) this.platform.vibrate('light');

    this._spawnSparks(195, 430, crit ? 18 : 10, crit ? '#fff099' : '#ff8c38', 110);
    if (crit) {
      this._addFloatingText(195, 390, '龙息暴燃！', '#ffe066', 18);
    }
    return true;
  }

  strikeHammer() {
    if (this.pendingRescue || this.adSim || this.daySummary) {
      return { outcome: 'blocked' };
    }
    if (this.swordTier >= SWORDS.length - 1) {
      this.showToast('已铸就绝世神兵「轩辕剑」，可售卖或交付委托！');
      return { outcome: 'max_tier' };
    }

    const zone = this.getGoldenZone();
    let quality = 'normal';
    if (this.gaugePos >= zone.sweetStart && this.gaugePos <= zone.sweetEnd) {
      quality = 'sweet';
    } else if (this.gaugePos >= zone.start && this.gaugePos <= zone.end) {
      quality = 'golden';
    }

    const odds = this.getForgeOdds(quality);
    const wasInTrance = this.tranceHitsLeft > 0;
    this.hammerAnim = 1.0;
    this.hitStop = quality === 'sweet' ? 0.055 : 0.035;
    this.shakeTime = quality === 'sweet' ? 0.20 : 0.12;
    this.shakeIntensity = quality === 'sweet' ? 7 : 4;
    this.forgesToday++;

    // 入神蓄力逻辑
    if (wasInTrance) {
      this.tranceHitsLeft = Math.max(0, this.tranceHitsLeft - 1);
    } else {
      const chargeMult = 1 + this.getUpgradeLevel('tranceCharge') * 0.18;
      if (quality === 'sweet') {
        this.combo++;
        this.tranceGauge = Math.min(100, this.tranceGauge + Math.round(30 * chargeMult));
      } else if (quality === 'golden') {
        this.combo++;
        this.tranceGauge = Math.min(100, this.tranceGauge + Math.round(20 * chargeMult));
      } else {
        this.combo = 0;
        this.tranceGauge = Math.max(0, this.tranceGauge - 8);
      }

      if (this.tranceGauge >= 100) {
        this.tranceGauge = 0;
        const extra = (this.getUpgradeLevel('tranceCharge') >= 4 ? 1 : 0) + (this.hasRelic('taie_intent') ? 1 : 0);
        this.tranceHitsLeft = 3 + extra;
        this.flashAlpha = 0.45;
        this.flashColor = '#ffe066';
        this._addFloatingText(195, 250, '✦ 剑心入神 · 免碎 ' + this.tranceHitsLeft + ' 锤 ✦', '#ffe066', 18);
        if (this.audio) this.audio.playTrance();
        if (this.platform) this.platform.vibrate('heavy');
      }
    }

    // 落锤冷却一点炉温
    this.temp = Math.max(this.getMinTemp(), this.temp - 5);

    const roll = this.rng();
    if (roll < odds.successRate) {
      // 成功升阶！
      this.swordTier++;
      this.totalForged++;
      if (this.swordTier > this.bestTier) this.bestTier = this.swordTier;
      this._unlockCodex(this.swordTier);

      const newSword = SWORDS[this.swordTier];
      if (this.audio) this.audio.playHammer(this.swordTier, quality, true);
      if (this.platform) this.platform.vibrate(quality === 'sweet' ? 'medium' : 'light');

      const sparkColor = quality === 'sweet' ? '#fff3a1' : newSword.blade.glow;
      this._spawnSparks(195, 315, quality === 'sweet' ? 28 : 18, sparkColor, 180);
      const label = quality === 'sweet' ? '完美落锤！' : quality === 'golden' ? '黄金重击！' : '锻打升阶！';
      this._addFloatingText(195, 212, label + ' ' + newSword.name, newSword.rarityColor, 17);
      this.flashAlpha = Math.max(this.flashAlpha, 0.22);
      this.flashColor = newSword.rarityColor;
      this.save();
      return { outcome: 'success', quality, newTier: this.swordTier };
    }

    if (roll < odds.successRate + odds.holdRate) {
      // 火候未足：保留当前阶位
      if (this.audio) this.audio.playHammer(this.swordTier, quality, false);
      this._spawnSparks(195, 315, 10, '#ffaa66', 110);
      this._addFloatingText(195, 295, '火候未足 · 剑坯无损', '#d6c8b4', 15);
      this.save();
      return { outcome: 'hold', quality, tier: this.swordTier };
    }

    // 剑胚碎裂 -> 进入挽回弹窗
    this.totalShattered++;
    this.shakeTime = 0.35;
    this.shakeIntensity = 11;
    this.flashAlpha = 0.5;
    this.flashColor = '#ff4433';
    if (this.audio) this.audio.playShatter();
    if (this.platform) this.platform.vibrate('heavy');
    this._spawnSparks(195, 315, 34, '#ff5c47', 220);

    const curSword = SWORDS[this.swordTier];
    const scrapGold = Math.max(5, Math.round(this.getSwordPrice(this.swordTier) * 0.15));
    this.pendingRescue = {
      tier: this.swordTier,
      swordName: curSword.name,
      scrapGold,
      adUsed: false
    };
    this.save();
    return { outcome: 'shatter_pending', quality, tier: this.swordTier, scrapGold };
  }

  // ---- 碎剑挽回 ----
  rescueWithScale() {
    if (!this.pendingRescue) return false;
    if (this.scales < 1) {
      this.showToast('裂龙鳞不足！可观看激励视频或找幽灵商人购买');
      return false;
    }
    this.scales -= 1;
    const savedName = this.pendingRescue.swordName;
    this.pendingRescue = null;
    this.flashAlpha = 0.38;
    this.flashColor = '#5ce3e8';
    this._addFloatingText(195, 285, '裂龙鳞护剑 · ' + savedName + ' 完好如初！', '#72f0f5', 16);
    if (this.audio) this.audio.playQuench();
    this.save();
    return true;
  }

  rescueWithAd() {
    if (!this.pendingRescue) return false;
    if (this.pendingRescue.adUsed) {
      this.showToast('本剑已使用过视频挽回');
      return false;
    }
    const self = this;
    const onReward = () => {
      if (!self.pendingRescue) return;
      const savedName = self.pendingRescue.swordName;
      self.pendingRescue = null;
      self.adSim = null;
      self.flashAlpha = 0.4;
      self.flashColor = '#ffe066';
      self._addFloatingText(195, 285, '神火重铸 · ' + savedName + ' 挽回成功！', '#ffe066', 16);
      if (self.audio) self.audio.playTrance();
      self.save();
    };
    const onCancel = (msg) => {
      self.adSim = null;
      self.showToast(msg || '已取消观看，未能挽回');
    };
    const onSimulate = (reason, rewardCb, cancelCb) => {
      self.adSim = {
        active: true,
        remaining: 2.0,
        total: 2.0,
        reason: reason || '神火重铸挽回',
        onReward: rewardCb,
        onCancel: cancelCb
      };
    };

    if (this.platform && typeof this.platform.showRewardedVideoAd === 'function') {
      this.platform.showRewardedVideoAd('rescue_sword', { onReward, onCancel, onSimulate });
    } else {
      onSimulate('神火重铸挽回', onReward, onCancel);
    }
    return true;
  }

  acceptShatter() {
    if (!this.pendingRescue) return false;
    const scrap = this.pendingRescue.scrapGold;
    this.pendingRescue = null;
    this.swordTier = 0;
    this.combo = 0;
    this.gold += scrap;
    this.dayEarned += scrap;
    this._addFloatingText(195, 300, '碎铁回收 +' + scrap + ' 两', '#c8a97e', 15);
    if (this.audio) this.audio.playCoin();
    this.save();
    return true;
  }

  // ---- 卖剑 & 交付委托 ----
  sellCurrentSword() {
    if (this.pendingRescue || this.adSim || this.daySummary) return false;
    if (this.swordTier < 1) {
      this.showToast('请先落锤锻出至少「凡铁剑」再售卖');
      return false;
    }
    const price = this.getSwordPrice(this.swordTier);
    const name = SWORDS[this.swordTier].name;
    this.gold += price;
    this.dayEarned += price;
    this.swordTier = 0;
    this.combo = 0;
    if (this.audio) this.audio.playCoin();
    if (this.platform) this.platform.vibrate('light');
    this._addFloatingText(195, 290, '售出 ' + name + ' +' + price + ' 两', '#ffd54f', 17);
    this._spawnSparks(195, 315, 16, '#ffd54f', 140);
    this.save();
    return price;
  }

  deliverCommission(commissionId) {
    if (this.pendingRescue || this.adSim || this.daySummary) return false;
    const idx = this.commissions.findIndex((c) => c.id === commissionId);
    if (idx === -1) return false;
    const order = this.commissions[idx];
    if (this.swordTier < order.reqTier) {
      this.showToast('当前剑胚未达 ' + SWORDS[order.reqTier].name + ' 阶位');
      return false;
    }

    const bonusGold = Math.round(order.rewardGold * this.getGoldMultiplier());
    this.gold += bonusGold;
    this.dayEarned += bonusGold;
    if (order.rewardScale > 0) {
      this.scales += order.rewardScale;
    }
    this.swordTier = 0;
    this.combo = 0;

    if (this.audio) this.audio.playCoin();
    if (this.platform) this.platform.vibrate('medium');
    const scaleTxt = order.rewardScale > 0 ? ' + ' + order.rewardScale + ' 裂龙鳞' : '';
    this.showToast('委托完成！获得 ' + bonusGold + ' 两' + scaleTxt);

    // 刷新该委托槽
    this.commissions[idx] = this._generateCommission(idx);
    this.save();
    return { bonusGold, rewardScale: order.rewardScale };
  }

  _refreshCommissions(force) {
    if (force || this.commissions.length < 3) {
      this.commissions = [
        this._generateCommission(0),
        this._generateCommission(1),
        this._generateCommission(2)
      ];
    }
  }

  _generateCommission(slot) {
    const cap = Math.max(2, Math.min(12, this.bestTier + 2));
    let reqTier;
    if (slot === 0) {
      reqTier = Math.max(1, Math.min(cap, Math.max(1, this.bestTier - 1)));
    } else if (slot === 1) {
      reqTier = Math.max(2, Math.min(cap, Math.max(2, this.bestTier)));
    } else {
      reqTier = Math.max(3, Math.min(12, Math.max(3, this.bestTier + 1)));
    }
    const clientObj = COMMISSION_CLIENTS[Math.floor(this.rng() * COMMISSION_CLIENTS.length)];
    const sword = SWORDS[reqTier];
    const mult = slot === 2 ? 1.75 : slot === 1 ? 1.52 : 1.38;
    const rewardGold = Math.round(sword.basePrice * mult);
    const rewardScale = reqTier >= 4 || slot === 2 ? 1 : 0;

    return {
      id: 'ord_' + this.day + '_' + slot + '_' + Math.floor(this.rng() * 100000),
      client: clientObj.client,
      title: clientObj.prefix + '：' + sword.name,
      reqTier,
      swordName: sword.name,
      rewardGold,
      rewardScale
    };
  }

  // ---- 锻造精通升级 ----
  buyUpgrade(id) {
    const upg = UPGRADES.find((u) => u.id === id);
    if (!upg) return false;
    const curLv = this.getUpgradeLevel(id);
    if (curLv >= upg.maxLevel) {
      this.showToast(upg.name + '已达满级');
      return false;
    }
    const cost = getUpgradeCost(upg, curLv);
    if (this.gold < cost) {
      this.showToast('银两不足，需 ' + cost + ' 两');
      return false;
    }
    this.gold -= cost;
    this.upgrades[id] = curLv + 1;
    if (this.audio) this.audio.playCoin();
    this.showToast(upg.name + ' 升至 Lv.' + (curLv + 1));
    this.save();
    return true;
  }

  // ---- 每日纳贡 & 幽灵商人 ----
  canSettleDay() {
    return this.dayEarned >= this.dayTribute;
  }

  settleDay(forceNext) {
    if (this.pendingRescue || this.adSim) return false;
    const passed = this.dayEarned >= this.dayTribute;
    if (!passed && !forceNext) {
      this.showToast('今日尚未达成纳贡目标（' + this.dayEarned + '/' + this.dayTribute + ' 两）');
      return false;
    }

    const bonusGold = passed ? Math.round(this.dayTribute * 0.25) : 0;
    const bonusScale = (passed ? 1 : 0) + (this.hasRelic('butian_shard') ? 1 : 0);
    this.gold += bonusGold;
    this.scales += bonusScale;

    const finishedDay = this.day;
    this.day += 1;
    const nextIsGhostDay = this.day % 3 === 0;

    this.daySummary = {
      day: finishedDay,
      earned: this.dayEarned,
      tribute: this.dayTribute,
      passed,
      bonusGold,
      bonusScale,
      nextDay: this.day,
      nextIsGhostDay
    };

    this.dayEarned = 0;
    this.forgesToday = 0;
    this.dayTribute = getDailyTribute(this.day);
    this._refreshCommissions(true);

    if (nextIsGhostDay) {
      this._buildGhostShop();
    } else {
      this.ghostShop.open = false;
    }

    if (this.audio) this.audio.playTrance();
    this.save();
    return this.daySummary;
  }

  closeDaySummary() {
    const wasGhost = this.daySummary && this.daySummary.nextIsGhostDay;
    this.daySummary = null;
    if (wasGhost) {
      this.ghostShop.open = true;
    }
  }

  isGhostMerchantHere() {
    return this.day % 3 === 0;
  }

  _buildGhostShop() {
    const discount = this.hasRelic('ghost_token') ? 0.8 : 1.0;
    const unownedRelics = RELICS.filter((r) => !this.hasRelic(r.id));
    const items = [];

    // 1. 裂龙鳞特惠包
    items.push({
      id: 'ghost_scales',
      type: 'scales',
      name: '裂龙鳞 ×2',
      desc: '幽灵商人私藏护剑奇珍，碎剑时可保剑坯无损',
      price: Math.round(140 * Math.pow(1.15, Math.floor(this.day / 3) - 1) * discount),
      qty: 2,
      sold: false
    });

    // 2. 稀有遗物（从未拥有池抽取）
    if (unownedRelics.length > 0) {
      const relic = unownedRelics[Math.floor(this.rng() * unownedRelics.length)];
      items.push({
        id: 'ghost_relic_' + relic.id,
        type: 'relic',
        relicId: relic.id,
        name: '遗物 · ' + relic.name,
        desc: relic.desc,
        price: Math.round(relic.price * discount),
        rarityColor: relic.color,
        sold: false
      });
    } else {
      items.push({
        id: 'ghost_scales_big',
        type: 'scales',
        name: '裂龙鳞 ×4',
        desc: '绝品龙鳞囊，助你直冲轩辕神兵',
        price: Math.round(250 * discount),
        qty: 4,
        sold: false
      });
    }

    // 3. 秘传赤炎炭（立刻入神满槽 + 满炉温）
    items.push({
      id: 'ghost_ember',
      type: 'trance_boost',
      name: '幽冥赤炎炭',
      desc: '立即将炉温升至 100°C，并直接触发剑心入神！',
      price: Math.round(95 * discount),
      sold: false
    });

    this.ghostShop = {
      day: this.day,
      items,
      open: false
    };
  }

  openGhostShop() {
    if (!this.isGhostMerchantHere()) {
      this.showToast('幽灵商人每逢第 3、6、9… 日子时现身');
      return false;
    }
    if (this.ghostShop.day !== this.day || !this.ghostShop.items.length) {
      this._buildGhostShop();
    }
    this.ghostShop.open = true;
    return true;
  }

  buyGhostItem(index) {
    if (!this.ghostShop.open) return false;
    const item = this.ghostShop.items[index];
    if (!item || item.sold) return false;
    if (this.gold < item.price) {
      this.showToast('银两不足，需 ' + item.price + ' 两');
      return false;
    }
    this.gold -= item.price;
    item.sold = true;

    if (item.type === 'scales') {
      this.scales += item.qty;
      this.showToast('购得裂龙鳞 ×' + item.qty);
    } else if (item.type === 'relic') {
      if (!this.hasRelic(item.relicId)) {
        this.relics.push(item.relicId);
      }
      this.showToast('获得遗物：' + item.name);
    } else if (item.type === 'trance_boost') {
      this.temp = 100;
      const extra = (this.getUpgradeLevel('tranceCharge') >= 4 ? 1 : 0) + (this.hasRelic('taie_intent') ? 1 : 0);
      this.tranceHitsLeft = Math.max(this.tranceHitsLeft, 3 + extra);
      this.showToast('赤炎燃炉！已进入剑心入神状态');
    }
    if (this.audio) this.audio.playCoin();
    this.save();
    return true;
  }

  // ---- 图鉴 ----
  _unlockCodex(tier) {
    if (tier < 1 || tier >= SWORDS.length) return;
    if (!this.codex[tier]) {
      this.codex[tier] = { count: 1, unlockedDay: this.day };
      this._addFloatingText(195, 186, '新收录图鉴：' + SWORDS[tier].name, '#80ffdb', 16);
    } else {
      this.codex[tier].count += 1;
    }
  }

  getUnlockedCodexCount() {
    return Object.keys(this.codex).length;
  }

  // ---- 试剑台 ----
  enterTrialWithTier(tier) {
    const t = Math.max(1, Math.min(SWORDS.length - 1, tier || this.swordTier || this.bestTier || 1));
    this.trial.selectedTier = t;
    this.activeTab = 'trial';
    this.selectedCodexTier = null;
    if (this.trial.targets.length === 0) {
      this._spawnTrialTarget();
    }
  }

  _spawnTrialTarget() {
    const kinds = ['bamboo', 'straw', 'ironwood'];
    const kind = kinds[Math.floor(this.rng() * kinds.length)];
    const x = 75 + this.rng() * 240;
    const y = 210 + this.rng() * 210;
    this.trial.targets.push({
      id: Math.random(),
      kind,
      x,
      y,
      w: kind === 'bamboo' ? 28 : 42,
      h: kind === 'bamboo' ? 115 : 88,
      scale: 0.1,
      swayPhase: this.rng() * Math.PI * 2
    });
  }

  performTrialSlash(x1, y1, x2, y2) {
    const dx = x2 - x1;
    const dy = y2 - y1;
    const dist = Math.hypot(dx, dy);
    let sx1 = x1;
    let sy1 = y1;
    let sx2 = x2;
    let sy2 = y2;
    // 若玩家是点按而非长划，自动生成一道斜斩剑气
    if (dist < 28) {
      const ang = -0.65 + (this.rng() - 0.5) * 0.5;
      sx1 = x2 - Math.cos(ang) * 95;
      sy1 = y2 - Math.sin(ang) * 95;
      sx2 = x2 + Math.cos(ang) * 95;
      sy2 = y2 + Math.sin(ang) * 95;
    }

    const sword = SWORDS[this.trial.selectedTier] || SWORDS[1];
    this.trial.trails.push({
      x1: sx1,
      y1: sy1,
      x2: sx2,
      y2: sy2,
      color: sword.blade.glow,
      life: 0.28,
      maxLife: 0.28
    });

    let hits = 0;
    for (let i = this.trial.targets.length - 1; i >= 0; i--) {
      const tgt = this.trial.targets[i];
      if (this._segmentHitsBox(sx1, sy1, sx2, sy2, tgt.x - tgt.w * 0.7, tgt.y - tgt.h * 0.55, tgt.w * 1.4, tgt.h * 1.1)) {
        hits++;
        this.trial.score += tgt.kind === 'ironwood' ? 30 : tgt.kind === 'straw' ? 20 : 10;
        this.trial.combo++;
        // 分裂成两半飞出
        this.trial.halves.push(
          { kind: tgt.kind, x: tgt.x, y: tgt.y - 16, vx: -65 - this.rng() * 50, vy: -95 - this.rng() * 40, rot: 0, vrot: -3.2, life: 0.85, top: true, w: tgt.w, h: tgt.h / 2 },
          { kind: tgt.kind, x: tgt.x, y: tgt.y + 16, vx: 55 + this.rng() * 45, vy: -30, rot: 0, vrot: 2.5, life: 0.85, top: false, w: tgt.w, h: tgt.h / 2 }
        );
        this._spawnSparks(tgt.x, tgt.y, 16, sword.blade.glow, 170);
        this._addFloatingText(tgt.x, tgt.y - 30, '断！+' + (tgt.kind === 'ironwood' ? 30 : tgt.kind === 'straw' ? 20 : 10), sword.rarityColor, 17);
        this.trial.targets.splice(i, 1);
      }
    }

    if (hits > 0) {
      this.shakeTime = 0.12;
      this.shakeIntensity = 5;
      if (this.platform) this.platform.vibrate('light');
    } else {
      this.trial.combo = 0;
    }
    if (this.audio) this.audio.playSlash(hits > 0);
    return hits;
  }

  _segmentHitsBox(x1, y1, x2, y2, bx, by, bw, bh) {
    // 采样 8 个点做轻量精确相交检测
    for (let i = 0; i <= 8; i++) {
      const t = i / 8;
      const px = x1 + (x2 - x1) * t;
      const py = y1 + (y2 - y1) * t;
      if (px >= bx && px <= bx + bw && py >= by && py <= by + bh) {
        return true;
      }
    }
    return false;
  }

  // ---- 主循环更新 ----
  update(rawDt) {
    const dt = Math.min(0.05, Math.max(0, rawDt));
    this.time += dt;

    // 模拟激励视频倒计时（浏览器预览）
    if (this.adSim && this.adSim.active) {
      this.adSim.remaining -= dt;
      if (this.adSim.remaining <= 0) {
        const cb = this.adSim.onReward;
        this.adSim = null;
        cb && cb();
      }
      return;
    }

    if (this.hitStop > 0) {
      this.hitStop = Math.max(0, this.hitStop - dt);
      return;
    }

    // 炉温自然冷却
    const retention = Math.pow(0.91, this.getUpgradeLevel('heatRetention'));
    const coolRate = (5.2 + (this.temp / 100) * 4.5) * retention;
    this.temp = Math.max(this.getMinTemp(), this.temp - coolRate * dt);

    // 节奏条游标往返
    if (!this.pendingRescue && !this.daySummary && !this.ghostShop.open && this.activeTab === 'forge') {
      const speed = SWORDS[this.swordTier].gaugeSpeed;
      this.gaugePos += this.gaugeDir * speed * dt;
      if (this.gaugePos >= 1) {
        this.gaugePos = 1;
        this.gaugeDir = -1;
      } else if (this.gaugePos <= 0) {
        this.gaugePos = 0;
        this.gaugeDir = 1;
      }
    }

    // 动画衰减
    if (this.hammerAnim > 0) this.hammerAnim = Math.max(0, this.hammerAnim - dt * 4.2);
    if (this.bellowsAnim > 0) this.bellowsAnim = Math.max(0, this.bellowsAnim - dt * 3.8);
    if (this.shakeTime > 0) this.shakeTime = Math.max(0, this.shakeTime - dt);
    if (this.flashAlpha > 0) this.flashAlpha = Math.max(0, this.flashAlpha - dt * 1.6);

    if (this.toast) {
      this.toast.life -= dt;
      if (this.toast.life <= 0) this.toast = null;
    }

    // 粒子更新
    for (let i = this.particles.length - 1; i >= 0; i--) {
      const p = this.particles[i];
      p.x += p.vx * dt;
      p.y += p.vy * dt;
      p.vy += p.gravity * dt;
      p.life -= dt;
      if (p.life <= 0) this.particles.splice(i, 1);
    }

    // 飘字更新
    for (let i = this.floatingTexts.length - 1; i >= 0; i--) {
      const ft = this.floatingTexts[i];
      ft.y += ft.vy * dt;
      ft.life -= dt;
      if (ft.life <= 0) this.floatingTexts.splice(i, 1);
    }

    // 试剑台更新
    if (this.activeTab === 'trial') {
      this.trial.spawnTimer -= dt;
      if (this.trial.spawnTimer <= 0 && this.trial.targets.length < 3) {
        this._spawnTrialTarget();
        this.trial.spawnTimer = 0.75;
      }
      for (let i = 0; i < this.trial.targets.length; i++) {
        const tgt = this.trial.targets[i];
        tgt.scale = Math.min(1, tgt.scale + dt * 5);
        tgt.swayPhase += dt * 2.2;
      }
      for (let i = this.trial.halves.length - 1; i >= 0; i--) {
        const h = this.trial.halves[i];
        h.x += h.vx * dt;
        h.y += h.vy * dt;
        h.vy += 380 * dt;
        h.rot += h.vrot * dt;
        h.life -= dt;
        if (h.life <= 0) this.trial.halves.splice(i, 1);
      }
      for (let i = this.trial.trails.length - 1; i >= 0; i--) {
        this.trial.trails[i].life -= dt;
        if (this.trial.trails[i].life <= 0) this.trial.trails.splice(i, 1);
      }
    }
  }

  // ---- 辅助反馈 ----
  showToast(text) {
    this.toast = { text, life: 2.3 };
  }

  _addFloatingText(x, y, text, color, size) {
    // 向上错开已有飘字，避免重叠遮挡剑身
    for (let i = 0; i < this.floatingTexts.length; i++) {
      const ft = this.floatingTexts[i];
      if (Math.abs(ft.y - y) < 24 && Math.abs(ft.x - x) < 90) {
        ft.y -= 24;
      }
    }
    if (this.floatingTexts.length >= 3) {
      this.floatingTexts.shift();
    }
    this.floatingTexts.push({
      x,
      y,
      vy: -36,
      text,
      color: color || '#ffffff',
      size: size || 16,
      life: 1.05,
      maxLife: 1.05
    });
  }

  _spawnSparks(x, y, count, color, speed) {
    for (let i = 0; i < count; i++) {
      const ang = this.rng() * Math.PI * 2;
      const spd = (0.35 + this.rng() * 0.75) * speed;
      this.particles.push({
        x,
        y,
        vx: Math.cos(ang) * spd,
        vy: Math.sin(ang) * spd - 45,
        gravity: 340,
        size: 1.8 + this.rng() * 2.8,
        color,
        life: 0.35 + this.rng() * 0.45,
        maxLife: 0.8
      });
    }
  }

  // ---- 存档 / 读档 ----
  serialize() {
    return {
      v: 1,
      gold: this.gold,
      scales: this.scales,
      day: this.day,
      dayEarned: this.dayEarned,
      dayTribute: this.dayTribute,
      forgesToday: this.forgesToday,
      totalForged: this.totalForged,
      totalShattered: this.totalShattered,
      bestTier: this.bestTier,
      swordTier: this.swordTier,
      temp: Math.round(this.temp),
      tranceGauge: this.tranceGauge,
      tranceHitsLeft: this.tranceHitsLeft,
      upgrades: this.upgrades,
      relics: this.relics,
      codex: this.codex,
      commissions: this.commissions,
      ghostShop: {
        day: this.ghostShop.day,
        items: this.ghostShop.items,
        open: false
      }
    };
  }

  deserialize(data) {
    if (!data || typeof data !== 'object') return false;
    if (typeof data.gold === 'number') this.gold = data.gold;
    if (typeof data.scales === 'number') this.scales = data.scales;
    if (typeof data.day === 'number') this.day = Math.max(1, data.day);
    if (typeof data.dayEarned === 'number') this.dayEarned = data.dayEarned;
    this.dayTribute = typeof data.dayTribute === 'number' ? data.dayTribute : getDailyTribute(this.day);
    if (typeof data.forgesToday === 'number') this.forgesToday = data.forgesToday;
    if (typeof data.totalForged === 'number') this.totalForged = data.totalForged;
    if (typeof data.totalShattered === 'number') this.totalShattered = data.totalShattered;
    if (typeof data.bestTier === 'number') this.bestTier = data.bestTier;
    if (typeof data.swordTier === 'number') this.swordTier = Math.max(0, Math.min(SWORDS.length - 1, data.swordTier));
    if (typeof data.temp === 'number') this.temp = Math.max(0, Math.min(100, data.temp));
    if (typeof data.tranceGauge === 'number') this.tranceGauge = Math.max(0, Math.min(100, data.tranceGauge));
    if (typeof data.tranceHitsLeft === 'number') this.tranceHitsLeft = Math.max(0, data.tranceHitsLeft);
    if (data.upgrades && typeof data.upgrades === 'object') {
      for (let i = 0; i < UPGRADES.length; i++) {
        const id = UPGRADES[i].id;
        if (typeof data.upgrades[id] === 'number') {
          this.upgrades[id] = data.upgrades[id];
        }
      }
    }
    if (Array.isArray(data.relics)) this.relics = data.relics.slice();
    if (data.codex && typeof data.codex === 'object') this.codex = Object.assign({}, data.codex);
    if (Array.isArray(data.commissions) && data.commissions.length > 0) {
      this.commissions = data.commissions;
    } else {
      this._refreshCommissions(true);
    }
    if (data.ghostShop && data.ghostShop.day === this.day) {
      this.ghostShop = {
        day: data.ghostShop.day,
        items: data.ghostShop.items || [],
        open: false
      };
    }
    return true;
  }

  save() {
    if (this.platform && this.platform.storage) {
      this.platform.storage.set(SAVE_KEY, this.serialize());
    }
  }

  load() {
    if (this.platform && this.platform.storage) {
      const saved = this.platform.storage.get(SAVE_KEY);
      if (saved) this.deserialize(saved);
    }
  }
}

module.exports = { ForgeEngine, SAVE_KEY };
