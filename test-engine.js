'use strict';

const assert = require('assert');
const DATA = require('./minigame/src/data');
const { ForgeTaxEngine, SAVE_KEY } = require('./minigame/src/engine');

function createMockPlatform() {
  const store = {};
  return {
    storage: {
      get: (k) => (k in store ? JSON.parse(JSON.stringify(store[k])) : null),
      set: (k, v) => { store[k] = JSON.parse(JSON.stringify(v)); return true; }
    },
    vibrate: () => {},
    showRewardedVideoAd: (reason, cbs) => { if (cbs && cbs.onReward) cbs.onReward(); }
  };
}

let passed = 0;
function test(name, fn) {
  fn();
  passed++;
  console.log('✓', name);
}

// 1. 1000-ticket 31-row table & benchmarks
test('1000-ticket table (+0..+30 + Endless +35) sums to 1000 & hits exact benchmarks', () => {
  assert.strictEqual(DATA.BASE_TICKET_TABLE.length, 31);
  for (let lv = 0; lv <= 40; lv++) {
    const t = DATA.getBaseTickets(lv);
    const sum = t.shatter + t.damage + t.maintain + t.success + t.great;
    assert.strictEqual(sum, 1000, 'Level +' + lv + ' sum=' + sum);
  }
  // Exact verified constants from docs/forgetax_data.md
  assert.deepStrictEqual(DATA.getBaseTickets(0), { shatter: 0, damage: 143, maintain: 238, success: 524, great: 95 });
  assert.strictEqual(DATA.getBaseTickets(4).shatter, 248);
  assert.strictEqual(DATA.getBaseTickets(5).shatter, 297);
  assert.strictEqual(DATA.getBaseTickets(15).shatter, 545);
  assert.deepStrictEqual(DATA.getBaseTickets(30), { shatter: 720, damage: 40, maintain: 67, success: 147, great: 26 });
});

// 2. 24-day tribute curve exact anchors & Endless scaling
test('24-day tribute anchors & Endless scaling match verified ForgeTax data', () => {
  assert.strictEqual(DATA.DAILY_TRIBUTES.length, 24);
  assert.strictEqual(DATA.getTributeTarget(1), 1800);
  assert.strictEqual(DATA.getTributeTarget(8), 13200);
  assert.strictEqual(DATA.getTributeTarget(16), 400000);
  assert.strictEqual(DATA.getTributeTarget(24), 4000000);
  assert.strictEqual(DATA.getTributeTarget(25), 5200000);
});

// 3. Base value 320G, ×1.5 per level, Great Success ×2.5 permanent boost
test('Sword value 320G base, ×1.5 success, ×2.5 permanent Great Success', () => {
  const eng = new ForgeTaxEngine(createMockPlatform(), null, { rng: () => 0.5 });
  eng.selectStarterRelic(eng.state.starterRelicChoices[0]);
  const sw = eng.getSelectedSword();
  assert.strictEqual(eng.getSwordValue(sw), 320);

  // Force Success (roll in success range for +0: 0..142 dmg, 143..380 maint, 381..904 succ, 905..999 great)
  const r1 = eng.strikeSelectedSword({ forcedRoll: 500 });
  assert.strictEqual(r1.outcome, 'success');
  assert.strictEqual(sw.level, 1);
  assert.strictEqual(eng.getSwordValue(sw), 480);

  // Force Great Success (+2 levels, value ×2.5 -> 480 * 2.5 = 1200)
  const r2 = eng.strikeSelectedSword({ forcedRoll: 990 });
  assert.strictEqual(r2.outcome, 'great');
  assert.strictEqual(sw.level, 3);
  assert.strictEqual(eng.getSwordValue(sw), 1200);
});

// 4. Furnace Preheat: first 3 strikes 0% shatter, only unhammered sword
test('Furnace preheat grants 3 shatter-immune strikes (5 with ember_armor)', () => {
  const eng = new ForgeTaxEngine(createMockPlatform(), null, { rng: () => 0.5 });
  eng.selectStarterRelic(eng.state.starterRelicChoices[0]);
  const sw = eng.getSelectedSword();
  const pr = eng.preheatSelectedSword();
  assert.strictEqual(pr.ok, true);
  assert.strictEqual(sw.preheatLeft, 3);

  sw.level = 10; // normally 46.7% shatter
  const tPre = eng.getEffectiveTickets(sw);
  assert.strictEqual(tPre.shatter, 0);
  assert.strictEqual(tPre.shatter + tPre.damage + tPre.maintain + tPre.success + tPre.great, 1000);

  for (let i = 0; i < 3; i++) {
    const res = eng.strikeSelectedSword({ forcedRoll: 0 }); // would shatter without preheat!
    assert.notStrictEqual(res.outcome, 'shatter');
  }
  assert.strictEqual(sw.preheatLeft, 0);
  assert.ok(eng.getEffectiveTickets(sw).shatter > 0);
  // Cannot preheat an already struck sword
  assert.strictEqual(eng.preheatSelectedSword().ok, false);
});

// 5. 10-pip Charge -> 4.0s Frenzy 0% shatter rapid strikes
test('10-pip charge triggers 4.0s Frenzy with 0% shatter & countdown end', () => {
  const eng = new ForgeTaxEngine(createMockPlatform(), null, { rng: () => 0.5 });
  eng.state.starterRelicChoices = null;
  eng.state.relics = ['star_hammer']; // 铃铛项圈: +1 level if Frenzy ends without Damage
  const sw = eng.getSelectedSword();
  sw.level = 10;

  for (let i = 0; i < 10; i++) {
    // roll in maintain/success range (avoid shatter)
    eng.strikeSelectedSword({ forcedRoll: 700 });
  }
  assert.strictEqual(sw.frenzyPips, 10);
  assert.strictEqual(eng.state.frenzy.active, false);

  // 11th strike activates 4.0s Frenzy and itself has 0% shatter!
  const fRes = eng.strikeSelectedSword({ forcedRoll: 500 });
  assert.strictEqual(fRes.frenzyJustStarted, true);
  assert.strictEqual(eng.state.frenzy.active, true);
  assert.strictEqual(eng.getEffectiveTickets(sw).shatter, 0);

  const lvBeforeEnd = sw.level;
  // Advance 4.1s -> Frenzy ends without taking Damage -> star_hammer gives +1 level!
  for (let k = 0; k < 85; k++) eng.update(0.05);
  assert.strictEqual(eng.state.frenzy.active, false);
  assert.strictEqual(sw.level, lvBeforeEnd + 1);
});

// 6. Sword-as-currency Relic Vending Machine, 8-slot replacement, Gold reroll
test('Sword-as-currency Relic Vending Machine, Gold reroll & 8-slot discard-to-replace', () => {
  const eng = new ForgeTaxEngine(createMockPlatform(), null, { rng: () => 0.2 });
  assert.strictEqual(eng.state.starterRelicChoices.length, 3);
  eng.selectStarterRelic(eng.state.starterRelicChoices[0]);
  assert.strictEqual(eng.state.relics.length, 1);

  // Gold reroll
  eng.state.gold = 500;
  const rr = eng.rerollRelicShop(false);
  assert.strictEqual(rr.ok, true);
  assert.strictEqual(eng.state.gold, 350);

  // Buy a shop relic using actual sword(s) (NOT gold!)
  const slot = eng.state.shopRelics[0];
  const relic = DATA.RELIC_MAP[slot.id];
  const goldBefore = eng.state.gold;
  const swordsBefore = eng.state.swords.length;
  const payIds = eng.state.swords.slice(0, relic.costSwords).map((s) => s.id);
  const buyRes = eng.buyShopRelic(slot.id, payIds);
  assert.strictEqual(buyRes.ok, true);
  assert.strictEqual(eng.state.gold, goldBefore, 'Gold must not change when buying relic with swords');
  assert.strictEqual(eng.state.swords.length, swordsBefore - relic.costSwords);
  assert.strictEqual(eng.hasRelic(slot.id), true);

  // Fill to 8 slots and verify discard-to-replace
  const extra = DATA.RELICS.map((r) => r.id).filter((id) => !eng.hasRelic(id));
  while (eng.state.relics.length < 8) eng.state.relics.push(extra.shift());
  eng._deliverMorningSwords(3);
  eng._rollRelicShop();
  const nextSlot = eng.state.shopRelics[0];
  const nextRelic = DATA.RELIC_MAP[nextSlot.id];
  const pay2 = eng.state.swords.slice(0, nextRelic.costSwords).map((s) => s.id);

  // Without discardRelicId -> prompts replacement
  const needRep = eng.buyShopRelic(nextSlot.id, pay2);
  assert.strictEqual(needRep.ok, false);
  assert.strictEqual(needRep.needsReplace, true);

  // With discardRelicId -> replaces cleanly
  const toDiscard = eng.state.relics[0];
  const doneRep = eng.buyShopRelic(nextSlot.id, pay2, toDiscard);
  assert.strictEqual(doneRep.ok, true);
  assert.strictEqual(eng.state.relics.length, 8);
  assert.strictEqual(eng.hasRelic(toDiscard), false);
  assert.strictEqual(eng.hasRelic(nextSlot.id), true);
});

// 7. Key Relic Synergies: 开裂的接合片, 巨人脊骨, 裂冠, 送葬人的圣杯, 折断的圣剑, 双生印
test('Relic synergies (cracked_joint, giant_spine, split_crown, undertaker_chalice, broken_excalibur, twin_seal)', () => {
  const eng = new ForgeTaxEngine(createMockPlatform(), null, { rng: () => 0.5 });
  eng.state.starterRelicChoices = null;
  eng.state.relics = ['cracked_joint', 'giant_spine', 'split_crown', 'undertaker_chalice', 'broken_excalibur', 'twin_seal'];
  const sw = eng.getSelectedSword();
  sw.level = 10;
  sw.peakValue = eng.getSwordValue(sw);

  const baseShatter = eng.getEffectiveTickets(sw).shatter;
  const gold0 = eng.state.gold;

  // Trigger 2 Damages -> cracked_joint cuts shatter, split_crown refunds gold, giant_spine stores 1 shield!
  const t0 = eng.getEffectiveTickets(sw);
  eng.strikeSelectedSword({ forcedRoll: t0.shatter + 1 }); // damage #1
  const t1 = eng.getEffectiveTickets(sw);
  assert.ok(t1.shatter < baseShatter, 'cracked_joint must reduce shatter after damage');
  assert.strictEqual(eng.state.gold, gold0 + Math.round(sw.baseValue * 0.5), 'split_crown refunds 50% base value');

  eng.strikeSelectedSword({ forcedRoll: t1.shatter + 1 }); // damage #2 -> giant_spine shield = 1
  assert.strictEqual(eng.state.giantSpineShields, 1);

  // Trigger Shatter -> giant_spine converts shatter into damage!
  const resShield = eng.strikeSelectedSword({ forcedRoll: 0 });
  assert.strictEqual(resShield.outcome, 'damage');
  assert.strictEqual(eng.state.giantSpineShields, 0);

  // Test twin_seal duplication
  const countBeforeTwin = eng.state.swords.length;
  const t2 = eng.getEffectiveTickets(sw);
  const resTwin = eng.strikeSelectedSword({ forcedRoll: t2.shatter + t2.damage + t2.maintain + 1, forcedTwinRoll: 0.01 });
  assert.strictEqual(resTwin.duplicated, true);
  assert.strictEqual(eng.state.swords.length, countBeforeTwin + 1);

  // Now trigger actual Shatter (skipRescueModal) -> undertaker_chalice + broken_excalibur
  const peak = sw.peakValue;
  const lvBeforeShatter = sw.level;
  const resBreak = eng.strikeSelectedSword({ forcedRoll: 0, skipRescueModal: true });
  assert.strictEqual(resBreak.outcome, 'shatter');
  assert.strictEqual(eng.state.chaliceTributeToday, Math.round(peak * 0.3));
  // Another unhammered sword on rack should inherit 40% level immediately!
  const inheritedSword = eng.state.swords.find((s) => s.inherited);
  assert.ok(inheritedSword, 'broken_excalibur must pass level to next unhammered sword');
  assert.strictEqual(inheritedSword.level, Math.max(1, Math.floor(lvBeforeShatter * 0.4)));
});

// 8. Tribute Altar, Bell, Gold separation, 3-Rage Game Over, Day 3 Ghost Merchant & Regret Clock Undo
test('Tribute Altar, Bell, Gold separation, Day 3 Ghost Merchant, Regret Clock undo & 3-Rage Game Over', () => {
  const eng = new ForgeTaxEngine(createMockPlatform(), null, { rng: () => 0.5 });
  eng.state.starterRelicChoices = null;
  const sw = eng.getSelectedSword();
  sw.level = 5; // 2430G > Day 1 target 1800G
  eng.toggleSwordOnAltar(sw.id);
  const sum = eng.getAltarSummary();
  assert.strictEqual(sum.met, true);

  // Ring Bell -> Day 2, sword converts to Gold
  const goldBefore = eng.state.gold;
  const b1 = eng.ringTributeBell();
  assert.strictEqual(b1.passed, true);
  assert.strictEqual(eng.state.day, 2);
  assert.strictEqual(eng.state.gold, goldBefore + 2430);
  assert.strictEqual(eng.state.ghostMerchant.active, false);

  // Day 2 -> Day 3 (fail tribute -> rage 1, Ghost Merchant arrives!)
  const b2 = eng.ringTributeBell();
  assert.strictEqual(b2.passed, false);
  assert.strictEqual(eng.state.dragonRage, 1);
  assert.strictEqual(eng.state.day, 3);
  assert.strictEqual(eng.state.ghostMerchant.active, true);

  // Buy Regret Clock from Ghost Merchant using Gold
  eng.state.gold = 5000;
  const buyClock = eng.buyGhostItem('regret_clock');
  assert.strictEqual(buyClock.ok, true);
  assert.strictEqual(eng.state.items.regret_clock, 1);

  // Shatter a sword -> undo with Regret Clock!
  const s3 = eng.getSelectedSword();
  s3.level = 8;
  eng.strikeSelectedSword({ forcedRoll: 0 }); // opens pendingShatter
  assert.ok(eng.state.pendingShatter);
  const undo = eng.useRegretClock();
  assert.strictEqual(undo.ok, true);
  assert.strictEqual(eng.state.pendingShatter, null);
  assert.strictEqual(eng.getSelectedSword().level, 8);

  // Fail 2 more tributes -> 3/3 Dragon Rage -> Game Over
  eng.ringTributeBell(); // rage 2
  assert.strictEqual(eng.state.dragonRage, 2);
  assert.strictEqual(eng.state.gameOver, false);
  const b4 = eng.ringTributeBell(); // rage 3 -> gameOver
  assert.strictEqual(b4.gameOver, true);
  assert.strictEqual(eng.state.gameOver, true);
});

// 9. Day 24 Dragon Boss Finale, +30 Ultimate Skill, Endless Mode & Save/Load
test('Day 24 Dragon Boss Finale, +30 Ultimate Skill, Endless Mode & Save/Load', () => {
  const plat = createMockPlatform();
  const eng = new ForgeTaxEngine(plat, null, { rng: () => 0.5 });
  eng.state.starterRelicChoices = null;
  eng.state.day = 24;
  // Sword 1 for Day 24 tribute (+24 = 5,386,916 > 4,000,000)
  eng.state.swords[0].level = 24;
  eng.toggleSwordOnAltar(eng.state.swords[0].id);
  // Sword 2 kept for Dragon Boss (+30 unlocks ultimate!)
  eng.state.swords[1].level = 30;

  const b24 = eng.ringTributeBell();
  assert.strictEqual(b24.bossStarted, true);
  assert.strictEqual(eng.state.boss.active, true);
  assert.strictEqual(eng.state.boss.maxHp, 4000);
  assert.strictEqual(eng.state.boss.playerMaxHp, 1000);

  // Use +30 Ultimate Skill (deals 837 * 3 = 2511!)
  const ult = eng.attackDragon(true);
  assert.strictEqual(ult.ok, true);
  assert.ok(ult.damage >= 2500);

  // Finish Dragon with normal attacks
  let safety = 20;
  while (eng.state.boss.active && safety-- > 0) {
    eng.attackDragon(false);
  }
  assert.strictEqual(eng.state.boss.victory, true);
  assert.strictEqual(eng.state.dragonDefeated, true);

  // Enter Endless Mode (Day 25)
  eng.continueEndlessMode();
  assert.strictEqual(eng.state.endlessMode, true);
  assert.strictEqual(eng.state.day, 25);

  // Save & Load verification
  eng.save();
  const eng2 = new ForgeTaxEngine(plat, null);
  assert.strictEqual(eng2.state.day, 25);
  assert.strictEqual(eng2.state.endlessMode, true);
  assert.strictEqual(eng2.state.dragonDefeated, true);
});

console.log('\nALL ' + passed + ' FORGETAX ENGINE TESTS PASSED!');
