'use strict';

const DATA = require('./data');

const SAVE_KEY = 'tiejiang_forgetax_save_v2';

function clonePlain(obj) {
  return JSON.parse(JSON.stringify(obj));
}

class ForgeTaxEngine {
  constructor(platform, sound, options) {
    this.platform = platform || null;
    this.sound = sound || null;
    this.rng = (options && typeof options.rng === 'function') ? options.rng : Math.random;

    // 视觉反馈态（不落盘）
    this.particles = [];
    this.floaters = [];
    this.shakeTime = 0;
    this.shakeMag = 0;
    this.hammerAnim = 0; // 0..1 挥锤动画
    this.flashColor = null;
    this.flashAlpha = 0;
    this.toast = null;
    this.toastTimer = 0;
    this.simAd = null; // 浏览器 2 秒模拟激励视频
    this.bossSlashAnim = 0;
    this.bossHitFlash = 0;

    // 模态交互态（UI 层读）
    this.activeTab = 'forge'; // forge | relics | altar | merchant
    this.swordPaymentModal = null; // { relicId, needed, selectedIds: [] }
    this.relicReplaceModal = null; // { relicId, paymentSwordIds }
    this.inspectedRelicId = null;

    this.state = this.createInitialState();
    this.load();
  }

  createInitialState() {
    const state = {
      version: 2,
      day: 1,
      gold: 200,
      dragonRage: 0,
      dragonDefeated: false,
      endlessMode: false,
      gameOver: false,
      nextSwordId: 1,
      swords: [],
      selectedSwordId: null,
      relics: [],
      starterRelicChoices: null,
      shopRelics: [], // [{ id, bought }]
      rerollsToday: 0,
      adRerollUsedToday: false,
      adRescueUsedToday: false,

      // 消耗品
      items: {
        dragon_scale: 1,
        regret_clock: 0,
        cool_stardust: 0
      },

      // 当日及遗物计数
      chaliceTributeToday: 0,
      giantSpineCharge: 0,
      giantSpineShields: 0,
      wireSheathUsedToday: false,
      twinCountToday: 0,
      pendingInheritLevel: 0,
      smithWillLeft: 2,

      // 入神态
      frenzy: {
        active: false,
        swordId: null,
        timeLeft: 0,
        duration: DATA.BASE_FRENZY_DURATION,
        tookDamage: false,
        strikesInFrenzy: 0
      },

      // 碎剑挽回弹窗 & 回溯快照
      pendingShatter: null, // { sword, prevSnapshot }
      prevStrikeSnapshot: null,

      // 幽灵商人（每3天）
      ghostMerchant: {
        active: false,
        stock: {}
      },

      // 每日结算摘要弹窗
      dayReport: null,

      // 第24天屠龙终局战（巨龙 4000 HP / 玩家 1000 HP）
      boss: {
        active: false,
        victory: false,
        defeat: false,
        hp: DATA.DRAGON_BOSS_MAX_HP,
        maxHp: DATA.DRAGON_BOSS_MAX_HP,
        playerHp: DATA.PLAYER_BOSS_MAX_HP,
        playerMaxHp: DATA.PLAYER_BOSS_MAX_HP,
        shield: 0,
        dragonAtkTimer: 2.8,
        timeLeft: 120,
        swordId: null,
        ultCooldown: 0,
        slashes: 0,
        totalDamage: 0
      },

      // 本局统计
      stats: {
        totalStrikes: 0,
        totalShatters: 0,
        totalGreat: 0,
        maxSwordLevel: 0,
        maxSwordValue: 0,
        tributesMet: 0,
        relicsBought: 0
      }
    };

    this.state = state;
    this._deliverMorningSwords(3);
    this._rollStarterRelics();
    this._rollRelicShop();
    return state;
  }

  restartRun() {
    this.swordPaymentModal = null;
    this.relicReplaceModal = null;
    this.inspectedRelicId = null;
    this.activeTab = 'forge';
    this.particles = [];
    this.floaters = [];
    this.state = this.createInitialState();
    this.save();
    this.showToast('新轮回开启：第1天免费三选一初始遗物', '#fde047');
  }

  hasRelic(id) {
    return this.state.relics.indexOf(id) !== -1;
  }

  getFrenzyRequiredPips() {
    return this.hasRelic('zealot_bellows') ? DATA.BASE_FRENZY_PIPS - 2 : DATA.BASE_FRENZY_PIPS;
  }

  getFrenzyDuration() {
    return this.hasRelic('focus_censer') ? DATA.BASE_FRENZY_DURATION + 1.5 : DATA.BASE_FRENZY_DURATION;
  }

  getPreheatStrikes() {
    return this.hasRelic('ember_armor') ? DATA.BASE_PREHEAT_STRIKES + 2 : DATA.BASE_PREHEAT_STRIKES;
  }

  getValueMultiplier() {
    return this.hasRelic('royal_seal') ? DATA.ROYAL_SEAL_VALUE_MULT : DATA.BASE_VALUE_MULT;
  }

  getSwordValue(sword) {
    if (!sword) return 0;
    const mult = this.getValueMultiplier();
    const gMult = sword.greatMult || 1;
    return Math.round(sword.baseValue * Math.pow(mult, sword.level) * gMult);
  }

  getSelectedSword() {
    const id = this.state.selectedSwordId;
    if (id == null) return this.state.swords[0] || null;
    for (let i = 0; i < this.state.swords.length; i++) {
      if (this.state.swords[i].id === id) return this.state.swords[i];
    }
    return this.state.swords[0] || null;
  }

  selectSword(swordId) {
    for (let i = 0; i < this.state.swords.length; i++) {
      if (this.state.swords[i].id === swordId) {
        this.state.selectedSwordId = swordId;
        if (this.sound) this.sound.playClick();
        return this.state.swords[i];
      }
    }
    return null;
  }

  isFrenzyActiveOn(sword) {
    return !!(sword && this.state.frenzy.active && this.state.frenzy.swordId === sword.id);
  }

  _createSword(level, baseValueOverride) {
    const baseVal = baseValueOverride != null
      ? baseValueOverride
      : (this.hasRelic('gilded_hilt') ? Math.round(DATA.BASE_SWORD_VALUE * 1.5) : DATA.BASE_SWORD_VALUE);
    let lv = Math.max(0, Math.floor(level || 0));
    let inherited = false;
    if (lv === 0 && this.state.pendingInheritLevel > 0) {
      lv = this.state.pendingInheritLevel;
      this.state.pendingInheritLevel = 0;
      inherited = true;
    }
    const sword = {
      id: this.state.nextSwordId++,
      level: lv,
      baseValue: baseVal,
      greatMult: 1,
      strikes: 0,
      preheated: false,
      preheatLeft: 0,
      frenzyPips: 0,
      damageStacks: 0,
      painBuff: false,
      unyieldingUsed: false,
      peakValue: 0,
      onAltar: false,
      inherited
    };
    sword.peakValue = this.getSwordValue(sword);
    if (sword.level > this.state.stats.maxSwordLevel) this.state.stats.maxSwordLevel = sword.level;
    if (sword.peakValue > this.state.stats.maxSwordValue) this.state.stats.maxSwordValue = sword.peakValue;
    return sword;
  }

  _deliverMorningSwords(count) {
    for (let i = 0; i < count; i++) {
      const sw = this._createSword(0);
      this.state.swords.push(sw);
    }
    if (!this.getSelectedSword() && this.state.swords.length > 0) {
      this.state.selectedSwordId = this.state.swords[0].id;
    }
  }

  _applyPendingInheritToExistingUnhammered() {
    if (this.state.pendingInheritLevel <= 0) return false;
    for (let i = 0; i < this.state.swords.length; i++) {
      const s = this.state.swords[i];
      if (s.strikes === 0 && !s.inherited && s.level === 0) {
        s.level = this.state.pendingInheritLevel;
        s.inherited = true;
        s.peakValue = Math.max(s.peakValue, this.getSwordValue(s));
        this.state.pendingInheritLevel = 0;
        this.showToast('残破圣剑触发：新剑继承 +' + s.level + ' 级！', '#c084fc');
        return true;
      }
    }
    return false;
  }

  _pickRandomRelics(count, excludeIds) {
    const exclude = new Set(excludeIds || []);
    const pool = DATA.RELICS.filter((r) => !exclude.has(r.id));
    const chosen = [];
    while (chosen.length < count && pool.length > 0) {
      const idx = Math.floor(this.rng() * pool.length);
      chosen.push(pool.splice(idx, 1)[0].id);
    }
    return chosen;
  }

  _rollStarterRelics() {
    // 第1天开局免费三选一初始遗物（优先确保不同流派）
    const byArch = {};
    for (let i = 0; i < DATA.RELICS.length; i++) {
      const r = DATA.RELICS[i];
      if (!byArch[r.archetype]) byArch[r.archetype] = [];
      byArch[r.archetype].push(r.id);
    }
    const archKeys = Object.keys(byArch);
    const picked = [];
    while (picked.length < 3 && archKeys.length > 0) {
      const aIdx = Math.floor(this.rng() * archKeys.length);
      const key = archKeys.splice(aIdx, 1)[0];
      const list = byArch[key];
      const rId = list[Math.floor(this.rng() * list.length)];
      picked.push(rId);
    }
    this.state.starterRelicChoices = picked;
  }

  _rollRelicShop() {
    const ids = this._pickRandomRelics(3, this.state.relics);
    this.state.shopRelics = ids.map((id) => ({ id, bought: false }));
  }

  selectStarterRelic(relicId) {
    if (!this.state.starterRelicChoices || this.state.starterRelicChoices.indexOf(relicId) === -1) {
      return { ok: false, reason: '无效初始遗物' };
    }
    this.state.relics.push(relicId);
    this.state.starterRelicChoices = null;
    this._rollRelicShop();
    if (this.sound) this.sound.playCoin();
    const relic = DATA.RELIC_MAP[relicId];
    this.showToast('获得初始遗物：' + relic.name, '#fde047');
    this.save();
    return { ok: true, relic };
  }

  // 计算当前剑的实时 1000 签牌五态概率（反映预热、入神、所有遗物）
  getEffectiveTickets(sword) {
    const sw = sword || this.getSelectedSword();
    if (!sw) {
      return Object.assign({}, DATA.ZERO_SHATTER_TICKETS);
    }
    const shatterImmune = (sw.preheatLeft > 0) || this.isFrenzyActiveOn(sw);
    const t = shatterImmune
      ? Object.assign({}, DATA.ZERO_SHATTER_TICKETS)
      : DATA.getBaseTickets(sw.level);

    if (!shatterImmune) {
      // 黑色绳结：基础破坏 -60 转维持
      if (this.hasRelic('steady_anvil') && t.shatter > 0) {
        const cut = Math.min(t.shatter, 60);
        t.shatter -= cut;
        t.maintain += cut;
      }

      // 开裂的接合片：每次损伤使当前剑破坏率相对降低15%（最高4层共60%）
      if (this.hasRelic('cracked_joint') && sw.damageStacks > 0 && t.shatter > 0) {
        const ratio = Math.min(0.6, sw.damageStacks * 0.15);
        const cut = Math.round(t.shatter * ratio);
        t.shatter -= cut;
        t.maintain += cut;
      }
    }

    // 败王玉玺 & 完美魔力核：大成功签牌加成
    let bonusGreat = 0;
    if (this.hasRelic('pain_temper') && sw.painBuff) bonusGreat += 120;
    if (this.hasRelic('swift_arm') && this.isFrenzyActiveOn(sw)) bonusGreat += 100;
    if (bonusGreat > 0) {
      let remaining = bonusGreat;
      const order = ['maintain', 'damage', 'success'];
      for (let i = 0; i < order.length && remaining > 0; i++) {
        const k = order[i];
        const take = Math.min(t[k], remaining);
        t[k] -= take;
        t.great += take;
        remaining -= take;
      }
    }

    // 兜底保证总和严格等于 1000
    const sum = t.shatter + t.damage + t.maintain + t.success + t.great;
    if (sum !== 1000) {
      t.maintain += (1000 - sum);
    }
    return t;
  }

  // 熔炉预热：仅未敲过的新剑可用，前3锤（余烬护甲前5锤）免碎
  preheatSelectedSword() {
    const sw = this.getSelectedSword();
    if (!sw) return { ok: false, reason: '剑架为空' };
    if (sw.strikes > 0) return { ok: false, reason: '已锻打过的剑无法再预热' };
    if (sw.preheated) return { ok: false, reason: '该剑已完成预热' };

    sw.preheated = true;
    sw.preheatLeft = this.getPreheatStrikes();
    if (this.sound) this.sound.playPreheat();
    this.spawnSparks(195, 360, 18, '#fb923c');
    this.addFloater('熔炉预热！前' + sw.preheatLeft + '锤免碎', 195, 310, '#fb923c', 15);
    this.showToast('预热完成：前 ' + sw.preheatLeft + ' 锤破坏率 0%', '#fb923c');
    this.save();
    return { ok: true, preheatLeft: sw.preheatLeft };
  }

  // 使用冷却的星屑：+5 入神充能
  useCoolStardust() {
    const sw = this.getSelectedSword();
    if (!sw) return { ok: false, reason: '无选中剑' };
    if (this.state.items.cool_stardust <= 0) return { ok: false, reason: '冷却的星屑不足' };
    if (this.isFrenzyActiveOn(sw)) return { ok: false, reason: '当前已在入神状态' };

    const req = this.getFrenzyRequiredPips();
    this.state.items.cool_stardust--;
    sw.frenzyPips = Math.min(req, sw.frenzyPips + 5);
    if (this.sound) this.sound.playFrenzyStart();
    this.spawnSparks(195, 360, 16, '#38bdf8');
    this.addFloater('星屑充能 +5', 195, 300, '#38bdf8', 16);
    this.save();
    return { ok: true, frenzyPips: sw.frenzyPips };
  }

  _captureStrikeSnapshot() {
    return clonePlain({
      swords: this.state.swords,
      selectedSwordId: this.state.selectedSwordId,
      gold: this.state.gold,
      chaliceTributeToday: this.state.chaliceTributeToday,
      giantSpineCharge: this.state.giantSpineCharge,
      giantSpineShields: this.state.giantSpineShields,
      wireSheathUsedToday: this.state.wireSheathUsedToday,
      twinCountToday: this.state.twinCountToday,
      pendingInheritLevel: this.state.pendingInheritLevel,
      frenzy: this.state.frenzy,
      stats: this.state.stats
    });
  }

  // 使用悔恨的发条：回溯上一锤（可在铁砧界面用，也可在碎剑弹窗用）
  useRegretClock() {
    if (this.state.items.regret_clock <= 0) return { ok: false, reason: '悔恨的发条不足' };
    const snap = this.state.pendingShatter ? this.state.pendingShatter.prevSnapshot : this.state.prevStrikeSnapshot;
    if (!snap) return { ok: false, reason: '没有可回溯的上一锤' };

    this.state.items.regret_clock--;
    this.state.swords = clonePlain(snap.swords);
    this.state.selectedSwordId = snap.selectedSwordId;
    this.state.gold = snap.gold;
    this.state.chaliceTributeToday = snap.chaliceTributeToday;
    this.state.giantSpineCharge = snap.giantSpineCharge;
    this.state.giantSpineShields = snap.giantSpineShields;
    this.state.wireSheathUsedToday = snap.wireSheathUsedToday;
    this.state.twinCountToday = snap.twinCountToday;
    this.state.pendingInheritLevel = snap.pendingInheritLevel;
    this.state.frenzy = clonePlain(snap.frenzy);
    this.state.stats = clonePlain(snap.stats);
    this.state.pendingShatter = null;
    this.state.prevStrikeSnapshot = null;

    if (this.sound) this.sound.playUndo();
    this.addFloater('发条回溯！时空倒流', 195, 310, '#c084fc', 16);
    this.showToast('悔恨的发条生效：已回溯上一锤', '#c084fc');
    this.save();
    return { ok: true };
  }

  // 核心 1000 签牌落锤锻造
  strikeSelectedSword(opts) {
    if (this.state.starterRelicChoices || this.state.pendingShatter || this.state.gameOver || this.state.boss.active) {
      return { ok: false, reason: '当前有待处理事件' };
    }
    const sw = this.getSelectedSword();
    if (!sw) return { ok: false, reason: '剑架上没有剑' };

    const snapshot = this._captureStrikeSnapshot();
    const reqPips = this.getFrenzyRequiredPips();
    let frenzyJustStarted = false;

    // 满格下一锤开启 4 秒入神！
    if (!this.isFrenzyActiveOn(sw) && sw.frenzyPips >= reqPips) {
      const dur = this.getFrenzyDuration();
      this.state.frenzy = {
        active: true,
        swordId: sw.id,
        timeLeft: dur,
        duration: dur,
        tookDamage: false,
        strikesInFrenzy: 0
      };
      sw.frenzyPips = 0;
      frenzyJustStarted = true;
      if (this.sound) this.sound.playFrenzyStart();
      this.flashColor = '#facc15';
      this.flashAlpha = 0.35;
      this.addFloater('入神开启！' + dur.toFixed(1) + '秒免碎狂敲！', 195, 250, '#fde047', 17);
    }

    const inFrenzy = this.isFrenzyActiveOn(sw);
    const tickets = this.getEffectiveTickets(sw);
    const roll = (opts && typeof opts.forcedRoll === 'number')
      ? Math.max(0, Math.min(999, Math.floor(opts.forcedRoll)))
      : Math.floor(this.rng() * 1000);

    // 消耗单次 buff 与预热次数
    sw.painBuff = false;
    if (sw.preheatLeft > 0) sw.preheatLeft--;
    sw.strikes++;
    this.state.stats.totalStrikes++;
    if (inFrenzy) {
      this.state.frenzy.strikesInFrenzy++;
    } else {
      sw.frenzyPips = Math.min(reqPips, sw.frenzyPips + 1);
    }

    let outcome = 'great';
    if (roll < tickets.shatter) outcome = 'shatter';
    else if (roll < tickets.shatter + tickets.damage) outcome = 'damage';
    else if (roll < tickets.shatter + tickets.damage + tickets.maintain) outcome = 'maintain';
    else if (roll < tickets.shatter + tickets.damage + tickets.maintain + tickets.success) outcome = 'success';
    else outcome = 'great';

    this.hammerAnim = 1.0;
    this.state.prevStrikeSnapshot = snapshot;

    let relicTriggered = null;

    // 自动保碎遗物拦截（破坏 -> 其他状态）
    if (outcome === 'shatter') {
      if (this.hasRelic('wire_sheath') && !this.state.wireSheathUsedToday) {
        this.state.wireSheathUsedToday = true;
        outcome = 'success';
        relicTriggered = '铁丝缠鞘抵消破坏并+1级！';
      } else if (this.hasRelic('unyielding_stone') && !sw.unyieldingUsed) {
        sw.unyieldingUsed = true;
        outcome = 'maintain';
        relicTriggered = '不倒基石护剑：破坏转为维持！';
      } else if (this.hasRelic('giant_spine') && this.state.giantSpineShields > 0) {
        this.state.giantSpineShields--;
        outcome = 'damage';
        relicTriggered = '巨人脊骨护盾：破坏转为损伤！';
      }
    }

    if (outcome === 'shatter') {
      if (this.sound) this.sound.playShatter();
      this.triggerShake(0.28, 10);
      this.flashColor = '#ef4444';
      this.flashAlpha = 0.35;
      this.spawnSparks(195, 360, 28, '#ef4444');

      // 如果有任意挽回手段（裂开的龙鳞 / 悔恨的发条 / 每日1次可选激励视频），弹挽回抉择框
      const canRescue = this.state.items.dragon_scale > 0 ||
        this.state.items.regret_clock > 0 ||
        !this.state.adRescueUsedToday;
      if (canRescue && !(opts && opts.skipRescueModal)) {
        this.state.pendingShatter = {
          swordId: sw.id,
          level: sw.level,
          peakValue: sw.peakValue,
          prevSnapshot: snapshot
        };
        this.save();
        return { ok: true, outcome: 'shatter_pending', roll, tickets, frenzyJustStarted };
      } else {
        const shatterInfo = this._finalizeShatter(sw);
        this.save();
        return { ok: true, outcome: 'shatter', roll, tickets, frenzyJustStarted, shatterInfo };
      }
    }

    // 非碎剑结果处理
    if (outcome === 'damage') {
      if (sw.level > 0) sw.level--;
      sw.damageStacks++;
      if (inFrenzy) this.state.frenzy.tookDamage = true;

      // 损伤流遗物联动
      if (this.hasRelic('giant_spine')) {
        this.state.giantSpineCharge++;
        if (this.state.giantSpineCharge >= 2) {
          this.state.giantSpineCharge = 0;
          if (this.state.giantSpineShields < 3) {
            this.state.giantSpineShields++;
            this.addFloater('巨人脊骨 +1 护盾', 195, 275, '#fb923c', 13);
          }
        }
      }
      if (this.hasRelic('split_crown')) {
        const refund = Math.round(sw.baseValue * 0.5);
        this.state.gold += refund;
        this.addFloater('裂冠 +' + refund + 'G', 250, 315, '#facc15', 13);
      }
      if (this.hasRelic('pain_temper')) {
        sw.painBuff = true;
      }

      if (this.sound) this.sound.playHammer(sw.level, 'damage');
      this.triggerShake(0.14, 5);
      this.spawnSparks(195, 360, 12, '#fb923c');
      this.addFloater(relicTriggered || '损伤 -1 级', 195, 305, '#fb923c', 15);
    } else if (outcome === 'maintain') {
      if (this.sound) this.sound.playHammer(sw.level, 'maintain');
      this.triggerShake(0.06, 2);
      this.spawnSparks(195, 360, 8, '#94a3b8');
      this.addFloater(relicTriggered || '维持不变', 195, 310, '#cbd5e1', 14);
    } else if (outcome === 'success') {
      sw.level += 1;
      const val = this.getSwordValue(sw);
      sw.peakValue = Math.max(sw.peakValue, val);
      if (sw.level > this.state.stats.maxSwordLevel) this.state.stats.maxSwordLevel = sw.level;
      if (val > this.state.stats.maxSwordValue) this.state.stats.maxSwordValue = val;
      if (this.sound) this.sound.playHammer(sw.level, 'success');
      this.triggerShake(0.08, 3);
      this.spawnSparks(195, 360, 16, '#38bdf8');
      this.addFloater(relicTriggered || ('成功 +' + sw.level), 195, 300, '#38bdf8', 17);
    } else if (outcome === 'great') {
      const m = this.getValueMultiplier();
      sw.level += 2;
      sw.greatMult = (sw.greatMult || 1) * (DATA.GREAT_SUCCESS_MULT / (m * m));
      this.state.stats.totalGreat++;
      const val = this.getSwordValue(sw);
      sw.peakValue = Math.max(sw.peakValue, val);
      if (sw.level > this.state.stats.maxSwordLevel) this.state.stats.maxSwordLevel = sw.level;
      if (val > this.state.stats.maxSwordValue) this.state.stats.maxSwordValue = val;
      if (this.sound) this.sound.playHammer(sw.level, 'great');
      this.triggerShake(0.14, 6);
      this.flashColor = '#fde047';
      this.flashAlpha = 0.22;
      this.spawnSparks(195, 360, 26, '#fde047');
      this.addFloater('大成功！+' + sw.level + ' (×2.5)', 195, 290, '#fde047', 19);
    }

    // 双生印：每次锻打 6% 概率复制一把同级剑（每日限2次）
    let duplicated = false;
    if (this.hasRelic('twin_seal') && this.state.twinCountToday < 2) {
      const twinRoll = (opts && typeof opts.forcedTwinRoll === 'number') ? opts.forcedTwinRoll : this.rng();
      if (twinRoll < 0.06) {
        this.state.twinCountToday++;
        const copy = this._createSword(sw.level, sw.baseValue);
        copy.greatMult = sw.greatMult || 1;
        copy.peakValue = Math.max(copy.peakValue, this.getSwordValue(copy));
        this.state.swords.push(copy);
        duplicated = true;
        this.addFloater('双生印！复制 +' + copy.level + ' 剑', 195, 260, '#34d399', 15);
      }
    }

    if (this.platform) this.platform.vibrate(outcome === 'great' ? 'medium' : 'light');
    this.save();
    return { ok: true, outcome, roll, tickets, level: sw.level, value: this.getSwordValue(sw), frenzyJustStarted, duplicated, relicTriggered };
  }

  // 碎剑弹窗：使用裂开的龙鳞护剑
  rescueWithDragonScale() {
    if (!this.state.pendingShatter) return { ok: false, reason: '当前无碎剑事件' };
    if (this.state.items.dragon_scale <= 0) return { ok: false, reason: '裂开的龙鳞不足' };
    this.state.items.dragon_scale--;
    this.state.pendingShatter = null;
    if (this.sound) this.sound.playCoin();
    this.spawnSparks(195, 360, 22, '#34d399');
    this.addFloater('裂开的龙鳞护剑成功！', 195, 300, '#34d399', 16);
    this.showToast('裂开的龙鳞抵挡了碎剑！', '#34d399');
    this.save();
    return { ok: true };
  }

  // 碎剑弹窗：可选 1/日 IAA 激励视频召应急龙鳞
  rescueWithRewardedAd() {
    if (!this.state.pendingShatter) return { ok: false, reason: '当前无碎剑事件' };
    if (this.state.adRescueUsedToday) return { ok: false, reason: '今日激励视频护剑已使用' };

    const complete = () => {
      this.state.adRescueUsedToday = true;
      this.state.pendingShatter = null;
      if (this.sound) this.sound.playCoin();
      this.addFloater('龙鳞降临！护剑成功', 195, 300, '#fde047', 16);
      this.showToast('激励视频奖励：已召唤龙鳞保住此剑', '#fde047');
      this.save();
    };

    if (this.platform && typeof this.platform.showRewardedVideoAd === 'function') {
      this.platform.showRewardedVideoAd('紧急龙鳞护剑', {
        onReward: complete,
        onCancel: (msg) => this.showToast(msg || '未完成观看', '#fb923c'),
        onSimulate: (reason, onReward, onCancel) => this.startSimulatedAd(reason, onReward, onCancel)
      });
    } else {
      complete();
    }
    return { ok: true };
  }

  // 碎剑弹窗：接受碎剑（触发兜底遗物）
  confirmShatter() {
    if (!this.state.pendingShatter) return { ok: false };
    const id = this.state.pendingShatter.swordId;
    this.state.pendingShatter = null;
    const sw = this.state.swords.find((s) => s.id === id);
    const info = sw ? this._finalizeShatter(sw) : null;
    this.save();
    return { ok: true, info };
  }

  _finalizeShatter(sword) {
    this.state.stats.totalShatters++;
    const idx = this.state.swords.findIndex((s) => s.id === sword.id);
    if (idx !== -1) this.state.swords.splice(idx, 1);

    if (this.state.frenzy.active && this.state.frenzy.swordId === sword.id) {
      this.state.frenzy.active = false;
      this.state.frenzy.swordId = null;
    }

    const info = { chaliceAdded: 0, inheritLevel: 0, ashGold: 0 };

    // 送葬人的圣杯：30% 历史最高价值直接计入今日贡额
    if (this.hasRelic('undertaker_chalice') && sword.peakValue > 0) {
      const add = Math.round(sword.peakValue * 0.3);
      this.state.chaliceTributeToday += add;
      info.chaliceAdded = add;
      this.addFloater('圣杯贡额 +' + DATA.formatGold(add), 195, 280, '#c084fc', 15);
    }

    // 残破圣剑：40% 强化等级（至少+1）继承给下一把未敲新剑
    if (this.hasRelic('broken_excalibur') && sword.level > 0) {
      const inh = Math.max(1, Math.floor(sword.level * 0.4));
      this.state.pendingInheritLevel = Math.max(this.state.pendingInheritLevel, inh);
      info.inheritLevel = inh;
      this._applyPendingInheritToExistingUnhammered();
    }

    // 灰烬税契：20% 历史最高价值转化为金币
    if (this.hasRelic('ash_tax') && sword.peakValue > 0) {
      const g = Math.round(sword.peakValue * 0.2);
      this.state.gold += g;
      info.ashGold = g;
      this.addFloater('灰烬税契 +' + DATA.formatGold(g) + 'G', 195, 330, '#facc15', 14);
    }

    if (this.state.selectedSwordId === sword.id) {
      this.state.selectedSwordId = this.state.swords.length > 0 ? this.state.swords[0].id : null;
    }

    this.addFloater('剑身碎裂！归零', 195, 305, '#ef4444', 17);
    return info;
  }

  // 遗物售卖机：用实体剑（剑币）购买遗物
  getRerollCost() {
    return 150 + this.state.rerollsToday * 100;
  }

  rerollRelicShop(useFreeAd) {
    if (useFreeAd) {
      if (this.state.adRerollUsedToday) return { ok: false, reason: '今日免费刷新已用完' };
      const complete = () => {
        this.state.adRerollUsedToday = true;
        this._rollRelicShop();
        if (this.sound) this.sound.playCoin();
        this.showToast('遗物售卖机已免费刷新！', '#fde047');
        this.save();
      };
      if (this.platform && typeof this.platform.showRewardedVideoAd === 'function') {
        this.platform.showRewardedVideoAd('免费刷新遗物商店', {
          onReward: complete,
          onCancel: (msg) => this.showToast(msg || '未完成观看', '#fb923c'),
          onSimulate: (reason, onReward, onCancel) => this.startSimulatedAd(reason, onReward, onCancel)
        });
      } else {
        complete();
      }
      return { ok: true };
    }

    const cost = this.getRerollCost();
    if (this.state.gold < cost) return { ok: false, reason: '金币不足（需 ' + cost + ' G）' };
    this.state.gold -= cost;
    this.state.rerollsToday++;
    this._rollRelicShop();
    if (this.sound) this.sound.playCoin();
    this.showToast('花费 ' + cost + 'G 刷新了遗物售卖机', '#facc15');
    this.save();
    return { ok: true, cost };
  }

  openSwordPaymentForRelic(relicId) {
    const slot = this.state.shopRelics.find((s) => s.id === relicId && !s.bought);
    if (!slot) return { ok: false, reason: '该遗物不可购买' };
    const relic = DATA.RELIC_MAP[relicId];
    if (this.state.swords.length < relic.costSwords) {
      this.showToast('实体剑不足！需要 ' + relic.costSwords + ' 把剑作为剑币', '#fb7185');
      return { ok: false, reason: '实体剑不足' };
    }
    this.swordPaymentModal = {
      relicId,
      needed: relic.costSwords,
      selectedIds: []
    };
    if (this.sound) this.sound.playClick();
    return { ok: true };
  }

  togglePaymentSword(swordId) {
    if (!this.swordPaymentModal) return;
    const arr = this.swordPaymentModal.selectedIds;
    const idx = arr.indexOf(swordId);
    if (idx !== -1) {
      arr.splice(idx, 1);
    } else if (arr.length < this.swordPaymentModal.needed) {
      arr.push(swordId);
    }
    if (this.sound) this.sound.playClick();
  }

  buyShopRelic(relicId, paymentSwordIds, discardRelicId) {
    const slot = this.state.shopRelics.find((s) => s.id === relicId && !s.bought);
    if (!slot) return { ok: false, reason: '该遗物已售罄或不在商店中' };
    const relic = DATA.RELIC_MAP[relicId];
    if (!relic) return { ok: false, reason: '未知遗物' };
    if (this.hasRelic(relicId)) return { ok: false, reason: '已拥有该遗物' };

    const ids = Array.isArray(paymentSwordIds) ? paymentSwordIds : [];
    const uniq = Array.from(new Set(ids));
    if (uniq.length !== relic.costSwords) {
      return { ok: false, reason: '需要支付 ' + relic.costSwords + ' 把实体剑（剑币）' };
    }
    for (let i = 0; i < uniq.length; i++) {
      if (!this.state.swords.some((s) => s.id === uniq[i])) {
        return { ok: false, reason: '所选实体剑不存在' };
      }
    }

    // 8 槽满时需指定弃置哪件旧遗物
    if (this.state.relics.length >= DATA.MAX_RELIC_SLOTS) {
      if (!discardRelicId || !this.hasRelic(discardRelicId)) {
        this.relicReplaceModal = { relicId, paymentSwordIds: uniq };
        this.swordPaymentModal = null;
        return { ok: false, needsReplace: true, reason: '遗物架已满 8/8，请选择弃置 1 件旧遗物' };
      }
      const dIdx = this.state.relics.indexOf(discardRelicId);
      this.state.relics.splice(dIdx, 1);
    }

    // 扣除实体剑（剑币）
    this.state.swords = this.state.swords.filter((s) => uniq.indexOf(s.id) === -1);
    if (this.state.frenzy.active && uniq.indexOf(this.state.frenzy.swordId) !== -1) {
      this.state.frenzy.active = false;
      this.state.frenzy.swordId = null;
    }
    if (!this.state.swords.some((s) => s.id === this.state.selectedSwordId)) {
      this.state.selectedSwordId = this.state.swords.length > 0 ? this.state.swords[0].id : null;
    }

    this.state.relics.push(relicId);
    slot.bought = true;
    this.state.stats.relicsBought++;
    this.swordPaymentModal = null;
    this.relicReplaceModal = null;

    if (this.sound) this.sound.playCoin();
    this.showToast('消耗 ' + relic.costSwords + ' 把剑换得遗物：' + relic.name, '#fde047');
    this.save();
    return { ok: true, relic };
  }

  // 贡台操作：放上 / 取回（摇铃前自由调整）
  toggleSwordOnAltar(swordId) {
    const sw = this.state.swords.find((s) => s.id === swordId);
    if (!sw) return { ok: false, reason: '未找到该剑' };
    sw.onAltar = !sw.onAltar;
    if (this.sound) this.sound.playClick();
    this.save();
    return { ok: true, onAltar: sw.onAltar };
  }

  getAltarSummary() {
    let altarSwordValue = 0;
    let altarCount = 0;
    for (let i = 0; i < this.state.swords.length; i++) {
      const s = this.state.swords[i];
      if (s.onAltar) {
        altarSwordValue += this.getSwordValue(s);
        altarCount++;
      }
    }
    const chalice = this.state.chaliceTributeToday;
    const totalTribute = altarSwordValue + chalice;
    const target = DATA.getTributeTarget(this.state.day);
    const goldMult = this.hasRelic('greed_scale') ? 1.4 : 1.0;
    const goldReward = Math.round(altarSwordValue * goldMult);
    const shortfall = Math.max(0, target - totalTribute);
    const willSave = shortfall > 0 &&
      this.hasRelic('smith_will') &&
      this.state.smithWillLeft > 0 &&
      (shortfall / target) <= 0.15;

    return {
      altarCount,
      altarSwordValue,
      chalice,
      totalTribute,
      target,
      goldReward,
      met: totalTribute >= target,
      shortfall,
      willSave
    };
  }

  // 敲响贡铃：结算今日纳贡，上交的剑转为金币（金币不能顶贡额）
  ringTributeBell() {
    if (this.state.pendingShatter || this.state.starterRelicChoices || this.state.gameOver || this.state.boss.active) {
      return { ok: false, reason: '当前无法摇铃' };
    }

    const sum = this.getAltarSummary();
    if (this.sound) this.sound.playBell();

    // 结束当前入神
    this.state.frenzy.active = false;
    this.state.frenzy.swordId = null;

    // 回收贡台上的剑并转化为金币
    this.state.swords = this.state.swords.filter((s) => !s.onAltar);
    this.state.gold += sum.goldReward;
    if (!this.state.swords.some((s) => s.id === this.state.selectedSwordId)) {
      this.state.selectedSwordId = this.state.swords.length > 0 ? this.state.swords[0].id : null;
    }

    let passed = sum.met;
    let waivedByWill = false;
    if (!passed && sum.willSave) {
      this.state.smithWillLeft--;
      passed = true;
      waivedByWill = true;
    }

    if (passed) {
      this.state.stats.tributesMet++;
      // 第24天达标后进入屠龙终局战！
      if (this.state.day === DATA.CONTRACT_DAYS && !this.state.dragonDefeated) {
        this.startDragonBoss();
        this.save();
        return { ok: true, passed: true, bossStarted: true, goldEarned: sum.goldReward };
      }
      this._advanceToNextDay(true, sum, waivedByWill);
      this.save();
      return { ok: true, passed: true, waivedByWill, goldEarned: sum.goldReward, day: this.state.day };
    } else {
      this.state.dragonRage++;
      if (this.sound) this.sound.playDragonRoar();
      this.triggerShake(0.35, 11);
      if (this.state.dragonRage >= DATA.MAX_DRAGON_RAGE) {
        this.state.gameOver = true;
        this.state.dayReport = {
          day: this.state.day,
          passed: false,
          gameOver: true,
          totalTribute: sum.totalTribute,
          target: sum.target,
          goldEarned: sum.goldReward,
          dragonRage: this.state.dragonRage
        };
        this.save();
        return { ok: true, passed: false, gameOver: true, dragonRage: this.state.dragonRage, goldEarned: sum.goldReward };
      }
      this._advanceToNextDay(false, sum, false);
      this.save();
      return { ok: true, passed: false, gameOver: false, dragonRage: this.state.dragonRage, goldEarned: sum.goldReward, day: this.state.day };
    }
  }

  _advanceToNextDay(passed, sum, waivedByWill) {
    const prevDay = this.state.day;
    this.state.day += 1;
    this.state.chaliceTributeToday = 0;
    this.state.wireSheathUsedToday = false;
    this.state.twinCountToday = 0;
    this.state.rerollsToday = 0;
    this.state.adRerollUsedToday = false;
    this.state.adRescueUsedToday = false;
    this.state.prevStrikeSnapshot = null;

    // 每日晨间送来 3 把基础剑（未交贡的旧剑保留！）
    this._deliverMorningSwords(3);
    this._rollRelicShop();

    // 幽灵商人每 3 天来访（Day 3, 6, 9, 12, 15, 18, 21, 24...）
    if (this.state.day % 3 === 0) {
      const stock = {};
      for (let i = 0; i < DATA.GHOST_ITEMS.length; i++) {
        stock[DATA.GHOST_ITEMS[i].id] = DATA.GHOST_ITEMS[i].stock;
      }
      this.state.ghostMerchant = { active: true, stock };
    } else {
      this.state.ghostMerchant = { active: false, stock: {} };
    }

    this.state.dayReport = {
      day: prevDay,
      nextDay: this.state.day,
      passed,
      waivedByWill,
      gameOver: false,
      totalTribute: sum.totalTribute,
      target: sum.target,
      goldEarned: sum.goldReward,
      dragonRage: this.state.dragonRage,
      ghostArrived: this.state.ghostMerchant.active
    };
  }

  // 幽灵商人：花金币买消耗品/额外剑胚
  buyGhostItem(itemId) {
    if (!this.state.ghostMerchant.active) return { ok: false, reason: '幽灵商人今日未到访' };
    const item = DATA.GHOST_ITEMS.find((it) => it.id === itemId);
    if (!item) return { ok: false, reason: '未知商品' };
    const left = this.state.ghostMerchant.stock[itemId] || 0;
    if (left <= 0) return { ok: false, reason: '已售罄' };

    const price = DATA.getGhostItemPrice(item, this.state.day);
    if (this.state.gold < price) return { ok: false, reason: '金币不足（需 ' + price + ' G）' };

    this.state.gold -= price;
    this.state.ghostMerchant.stock[itemId] = left - 1;

    if (itemId === 'iron_blank') {
      const sw = this._createSword(0);
      this.state.swords.push(sw);
      if (!this.state.selectedSwordId) this.state.selectedSwordId = sw.id;
    } else if (itemId === 'refined_blank') {
      const sw = this._createSword(3);
      this.state.swords.push(sw);
      if (!this.state.selectedSwordId) this.state.selectedSwordId = sw.id;
    } else {
      this.state.items[itemId] = (this.state.items[itemId] || 0) + 1;
    }

    if (this.sound) this.sound.playCoin();
    this.showToast('购得 ' + item.name, '#34d399');
    this.save();
    return { ok: true, price, item };
  }

  // 第24天 屠龙终局战
  startDragonBoss() {
    if (this.state.swords.length === 0) {
      // 防止玩家把全部剑都交贡后软锁，赠一把残火铁剑
      this.state.swords.push(this._createSword(5));
    }
    // 默认选价值最高的神剑出战
    let best = this.state.swords[0];
    for (let i = 1; i < this.state.swords.length; i++) {
      if (this.getSwordValue(this.state.swords[i]) > this.getSwordValue(best)) {
        best = this.state.swords[i];
      }
    }
    this.state.boss = {
      active: true,
      victory: false,
      defeat: false,
      hp: DATA.DRAGON_BOSS_MAX_HP,
      maxHp: DATA.DRAGON_BOSS_MAX_HP,
      playerHp: DATA.PLAYER_BOSS_MAX_HP,
      playerMaxHp: DATA.PLAYER_BOSS_MAX_HP,
      shield: this.hasRelic('undertaker_chalice') ? 150 : 0,
      dragonAtkTimer: 2.8,
      timeLeft: 120,
      swordId: best.id,
      ultCooldown: 0,
      slashes: 0,
      totalDamage: 0
    };
    this.state.dayReport = null;
    if (this.sound) this.sound.playDragonRoar();
    this.showToast('第24天契约终结！拔出最强神剑迎战贪婪巨龙！', '#fde047');
  }

  getBossSword() {
    const id = this.state.boss.swordId;
    const found = this.state.swords.find((s) => s.id === id);
    return found || this.state.swords[0] || null;
  }

  selectBossSword(swordId) {
    if (this.state.swords.some((s) => s.id === swordId)) {
      this.state.boss.swordId = swordId;
      if (this.sound) this.sound.playClick();
    }
  }

  attackDragon(useUltimate) {
    const b = this.state.boss;
    if (!b.active || b.victory || b.defeat) return { ok: false };
    const sw = this.getBossSword();
    if (!sw) return { ok: false };

    const val = this.getSwordValue(sw);
    const atk = DATA.getBossAttackPower(val);
    let dmg = 0;
    if (useUltimate) {
      if (sw.level < 30) return { ok: false, reason: '需 +30 弑龙终极剑解锁' };
      if (b.ultCooldown > 0) return { ok: false, reason: '技能冷却中' };
      dmg = atk * 3;
      b.ultCooldown = 3.5;
      this.flashColor = '#fde047';
      this.flashAlpha = 0.45;
      this.triggerShake(0.32, 12);
      if (this.sound) this.sound.playSlash(true);
      this.spawnSparks(195, 250, 36, '#fde047');
      this.addFloater('弑龙圣斩！-' + dmg, 195, 200, '#fde047', 21);
    } else {
      dmg = atk;
      this.triggerShake(0.1, 5);
      if (this.sound) this.sound.playSlash(false);
      this.spawnSparks(195 + (this.rng() - 0.5) * 90, 240 + (this.rng() - 0.5) * 50, 14, '#fb7185');
      this.addFloater('-' + dmg, 195 + (this.rng() - 0.5) * 60, 215, '#fbbf24', 17);
    }

    this.bossSlashAnim = 1.0;
    this.bossHitFlash = 1.0;
    b.hp = Math.max(0, b.hp - dmg);
    b.slashes++;
    b.totalDamage += dmg;

    if (b.hp <= 0) {
      b.active = false;
      b.victory = true;
      this.state.dragonDefeated = true;
      if (this.sound) this.sound.playFrenzyStart();
      this.spawnSparks(195, 250, 48, '#fde047');
      this.save();
      return { ok: true, damage: dmg, victory: true };
    }
    return { ok: true, damage: dmg, hpLeft: b.hp };
  }

  continueEndlessMode() {
    this.state.boss.victory = false;
    this.state.boss.active = false;
    this.state.endlessMode = true;
    this._advanceToNextDay(true, { totalTribute: DATA.getTributeTarget(24), target: DATA.getTributeTarget(24), goldReward: 0 }, false);
    this.state.dayReport = null;
    this.showToast('已进入无尽模式！挑战更高贡额与神剑极限', '#fde047');
    this.save();
  }

  // 2秒浏览器模拟激励视频
  startSimulatedAd(reason, onReward, onCancel) {
    this.simAd = {
      reason: reason || '激励视频奖励',
      remaining: 2.0,
      onReward,
      onCancel
    };
  }

  cancelSimulatedAd() {
    if (!this.simAd) return;
    const cb = this.simAd.onCancel;
    this.simAd = null;
    if (cb) cb('已取消观看');
  }

  // 每帧更新
  update(dt) {
    const step = Math.min(0.05, Math.max(0, dt || 0));

    if (this.hammerAnim > 0) this.hammerAnim = Math.max(0, this.hammerAnim - step * 6.5);
    if (this.bossSlashAnim > 0) this.bossSlashAnim = Math.max(0, this.bossSlashAnim - step * 5.0);
    if (this.bossHitFlash > 0) this.bossHitFlash = Math.max(0, this.bossHitFlash - step * 4.5);
    if (this.shakeTime > 0) this.shakeTime = Math.max(0, this.shakeTime - step);
    if (this.flashAlpha > 0) this.flashAlpha = Math.max(0, this.flashAlpha - step * 1.4);
    if (this.toastTimer > 0) {
      this.toastTimer -= step;
      if (this.toastTimer <= 0) this.toast = null;
    }

    // 模拟激励视频倒计时
    if (this.simAd) {
      this.simAd.remaining -= step;
      if (this.simAd.remaining <= 0) {
        const cb = this.simAd.onReward;
        this.simAd = null;
        if (cb) cb();
      }
    }

    // 入神 4 秒倒计时
    if (this.state.frenzy.active) {
      this.state.frenzy.timeLeft -= step;
      if (this.state.frenzy.timeLeft <= 0) {
        const swId = this.state.frenzy.swordId;
        const tookDamage = this.state.frenzy.tookDamage;
        this.state.frenzy.active = false;
        this.state.frenzy.timeLeft = 0;
        this.state.frenzy.swordId = null;

        // 连星锤印：入神结束时未受损伤，额外 +1 级
        if (!tookDamage && this.hasRelic('star_hammer')) {
          const sw = this.state.swords.find((s) => s.id === swId);
          if (sw) {
            sw.level += 1;
            const val = this.getSwordValue(sw);
            sw.peakValue = Math.max(sw.peakValue, val);
            if (sw.level > this.state.stats.maxSwordLevel) this.state.stats.maxSwordLevel = sw.level;
            if (val > this.state.stats.maxSwordValue) this.state.stats.maxSwordValue = val;
            this.addFloater('连星锤印！无伤入神 +1 级', 195, 270, '#fde047', 16);
          }
        }
        this.save();
      }
    }

    // 屠龙终局战倒计时、巨龙吐息 & 终极技冷却
    if (this.state.boss.active) {
      const b = this.state.boss;
      if (b.ultCooldown > 0) {
        b.ultCooldown = Math.max(0, b.ultCooldown - step);
      }
      b.dragonAtkTimer = (b.dragonAtkTimer || 2.8) - step;
      if (b.dragonAtkTimer <= 0) {
        b.dragonAtkTimer = 2.8;
        let incoming = 65;
        if (b.shield > 0) {
          const absorbed = Math.min(b.shield, incoming);
          b.shield -= absorbed;
          incoming -= absorbed;
        }
        if (incoming > 0) {
          b.playerHp = Math.max(0, b.playerHp - incoming);
          this.triggerShake(0.18, 7);
          this.addFloater('龙焰 -' + incoming, 195, 420, '#ef4444', 15);
        }
      }
      b.timeLeft -= step;
      if ((b.timeLeft <= 0 || b.playerHp <= 0) && b.hp > 0) {
        b.active = false;
        b.defeat = true;
        if (this.sound) this.sound.playDragonRoar();
        this.save();
      }
    }

    // 粒子
    for (let i = this.particles.length - 1; i >= 0; i--) {
      const p = this.particles[i];
      p.x += p.vx * step;
      p.y += p.vy * step;
      p.vy += 420 * step;
      p.life -= step;
      if (p.life <= 0) this.particles.splice(i, 1);
    }

    // 飘字
    for (let i = this.floaters.length - 1; i >= 0; i--) {
      const f = this.floaters[i];
      f.y -= 42 * step;
      f.life -= step;
      if (f.life <= 0) this.floaters.splice(i, 1);
    }
  }

  triggerShake(duration, mag) {
    this.shakeTime = Math.max(this.shakeTime, duration);
    this.shakeMag = Math.max(this.shakeMag, mag);
  }

  spawnSparks(x, y, count, color) {
    for (let i = 0; i < count; i++) {
      const angle = this.rng() * Math.PI * 2;
      const speed = 70 + this.rng() * 210;
      this.particles.push({
        x,
        y,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed - 90,
        size: 2 + this.rng() * 3,
        color,
        life: 0.35 + this.rng() * 0.35,
        maxLife: 0.7
      });
    }
  }

  addFloater(text, x, y, color, size) {
    this.floaters.push({
      text,
      x,
      y,
      color: color || '#ffffff',
      size: size || 15,
      life: 1.05,
      maxLife: 1.05
    });
  }

  showToast(text, color) {
    this.toast = { text, color: color || '#fde047' };
    this.toastTimer = 2.4;
  }

  save() {
    if (!this.platform || !this.platform.storage) return false;
    try {
      const copy = clonePlain(this.state);
      // 落盘时不保留大快照
      copy.prevStrikeSnapshot = null;
      return this.platform.storage.set(SAVE_KEY, copy);
    } catch (e) {
      return false;
    }
  }

  load() {
    if (!this.platform || !this.platform.storage) return false;
    try {
      const saved = this.platform.storage.get(SAVE_KEY);
      if (saved && saved.version === 2 && Array.isArray(saved.swords)) {
        this.state = Object.assign(this.state, saved);
        return true;
      }
    } catch (e) {}
    return false;
  }
}

module.exports = { ForgeTaxEngine, SAVE_KEY };
