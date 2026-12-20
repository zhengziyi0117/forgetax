'use strict';

const assert = require('assert');
const { ForgeEngine } = require('./minigame/src/engine');
const { SWORDS } = require('./minigame/src/data');

// 内存存储模拟
function makeMockPlatform() {
  const store = {};
  return {
    storage: {
      get: (k) => (k in store ? JSON.parse(store[k]) : null),
      set: (k, v) => { store[k] = JSON.stringify(v); return true; }
    },
    vibrate: () => {},
    createAudioContext: () => null,
    showRewardedVideoAd: (reason, cbs) => {
      cbs.onSimulate(reason, cbs.onReward, cbs.onCancel);
    }
  };
}

// 1. 鼓风升温与自然冷却
{
  const eng = new ForgeEngine({ platform: makeMockPlatform(), rng: () => 0.1 });
  const t0 = eng.temp;
  eng.pumpBellows();
  assert(eng.temp > t0, 'Bellows should raise temperature');
  const tHot = eng.temp;
  eng.update(0.05);
  eng.update(0.05);
  assert(eng.temp < tHot, 'Temperature should cool over time');
  console.log('[PASS] 1. Bellows heating & cooling');
}

// 2. 节奏落锤升阶 + 黄金区连击 -> 入神免碎
{
  const eng = new ForgeEngine({ platform: makeMockPlatform(), rng: () => 0.05 });
  eng.temp = 90;
  // 将游标定在完美中心 0.50，连敲 4 次蓄满入神槽
  for (let i = 0; i < 4; i++) {
    eng.gaugePos = 0.5;
    const res = eng.strikeHammer();
    assert.strictEqual(res.outcome, 'success');
  }
  assert(eng.swordTier >= 4, 'Sword should upgrade to tier >= 4');
  assert(eng.tranceHitsLeft >= 2, 'Trance mode should activate after consecutive sweet hits');
  const odds = eng.getForgeOdds('normal');
  assert.strictEqual(odds.shatterRate, 0, 'Shatter rate must be 0% during trance');
  assert(eng.getUnlockedCodexCount() >= 4, 'Codex should unlock forged swords');
  console.log('[PASS] 2. Rhythm hammer, golden hits, trance shatter-proof & codex unlock');
}

// 3. 碎剑 -> 裂龙鳞挽回 & 激励视频(2s模拟)挽回 & 接受碎裂
{
  // rng 始终返回 0.99 强制触发碎裂
  const eng = new ForgeEngine({ platform: makeMockPlatform(), rng: () => 0.99 });
  eng.swordTier = 5;
  eng.tranceHitsLeft = 0;
  eng.temp = 30;
  eng.gaugePos = 0.05; // 非黄金区
  const res1 = eng.strikeHammer();
  assert.strictEqual(res1.outcome, 'shatter_pending', 'Should enter rescue modal on shatter');
  const scalesBefore = eng.scales;
  assert.strictEqual(eng.rescueWithScale(), true);
  assert.strictEqual(eng.scales, scalesBefore - 1);
  assert.strictEqual(eng.swordTier, 5, 'Sword tier preserved after scale rescue');
  assert.strictEqual(eng.pendingRescue, null);

  // 再次碎裂 -> 激励视频挽回
  const res2 = eng.strikeHammer();
  assert.strictEqual(res2.outcome, 'shatter_pending');
  assert.strictEqual(eng.rescueWithAd(), true);
  assert(eng.adSim && eng.adSim.active, 'Browser ad simulation should start');
  // 推进 2.1 秒完成模拟倒计时
  for (let i = 0; i < 45; i++) eng.update(0.05);
  assert.strictEqual(eng.adSim, null, 'Ad sim should complete');
  assert.strictEqual(eng.pendingRescue, null, 'Rescue modal should close after reward');
  assert.strictEqual(eng.swordTier, 5, 'Sword tier preserved after ad rescue');

  // 第三次碎裂 -> 接受碎裂拿碎铁银两
  const goldBefore = eng.gold;
  eng.strikeHammer();
  assert.strictEqual(eng.acceptShatter(), true);
  assert.strictEqual(eng.swordTier, 0, 'Sword resets to tier 0 after accepting shatter');
  assert(eng.gold > goldBefore, 'Scrap gold awarded');
  console.log('[PASS] 3. Shatter rescue (裂龙鳞, 2s rewarded ad sim, accept shatter)');
}

// 4. 委托交付 + 永久升级 + 每日纳贡 + 第3天幽灵商人 & 遗物购买
{
  const eng = new ForgeEngine({ platform: makeMockPlatform(), rng: () => 0.1 });
  const firstOrder = eng.commissions[0];
  eng.swordTier = firstOrder.reqTier;
  const g0 = eng.gold;
  const del = eng.deliverCommission(firstOrder.id);
  assert(del && del.bonusGold > 0, 'Commission delivery should award bonus gold');
  assert(eng.gold > g0);

  // 永久升级
  eng.gold += 500;
  assert.strictEqual(eng.buyUpgrade('bellowsPower'), true);
  assert.strictEqual(eng.getUpgradeLevel('bellowsPower'), 1);

  // 推进到第 3 天触发幽灵商人
  eng.dayEarned = eng.dayTribute;
  eng.settleDay(false); // -> Day 2
  eng.closeDaySummary();
  assert.strictEqual(eng.day, 2);

  eng.dayEarned = eng.dayTribute;
  const sum = eng.settleDay(false); // -> Day 3
  assert.strictEqual(eng.day, 3);
  assert.strictEqual(sum.nextIsGhostDay, true);
  eng.closeDaySummary();
  assert.strictEqual(eng.ghostShop.open, true, 'Ghost merchant should open on Day 3');
  eng.gold += 2000;
  assert.strictEqual(eng.buyGhostItem(1), true, 'Should be able to buy relic from Ghost Merchant');
  assert(eng.relics.length >= 1, 'Relic should be added to Relic Rack');
  console.log('[PASS] 4. Commissions, upgrades, daily tribute & Day 3 Ghost Merchant');
}

// 5. 试剑台斩击 + 存档读档闭环
{
  const plat = makeMockPlatform();
  const eng1 = new ForgeEngine({ platform: plat, rng: () => 0.2 });
  eng1.gold = 999;
  eng1.swordTier = 6;
  eng1.codex[6] = { count: 2, unlockedDay: 1 };
  eng1.save();

  eng1.enterTrialWithTier(6);
  const tgt = eng1.trial.targets[0];
  const hits = eng1.performTrialSlash(tgt.x - 40, tgt.y - 20, tgt.x + 40, tgt.y + 20);
  assert(hits >= 1, 'Trial slash should hit spawned target');
  assert(eng1.trial.score > 0);

  const eng2 = new ForgeEngine({ platform: plat, rng: () => 0.2 });
  assert.strictEqual(eng2.gold, 999, 'Loaded gold matches');
  assert.strictEqual(eng2.swordTier, 6, 'Loaded sword tier matches');
  assert.strictEqual(eng2.codex[6].count, 2, 'Loaded codex matches');
  assert.strictEqual(SWORDS.length, 13, 'Raw billet + 12 famous swords = 13 entries');
  console.log('[PASS] 5. Trial arena slashing & save/load round-trip');
}

console.log('ALL ENGINE SMOKE TESTS PASSED!');
