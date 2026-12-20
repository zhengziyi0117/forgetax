'use strict';

const THREE = require('../libs/three.min');
const { SoundEngine } = require('./audio');
const { ForgeTaxEngine } = require('./engine');
const { WorkshopScene3D } = require('./scene3d');
const { Hud2D } = require('./hud2d');

function startGame(platform) {
  const view = platform.createMainCanvas({ webgl: true });
  if (!view) return null;

  const sound = new SoundEngine(platform);
  const engine = new ForgeTaxEngine(platform, sound);
  const scene3d = new WorkshopScene3D(THREE, platform, view, engine);
  const hud = new Hud2D(platform, view, engine);
  if (hud.canvas) {
    scene3d.attachHudCanvas(hud.canvas);
  }

  let station = 'forge';
  let merchantOpen = false;

  function setStation(next) {
    if (next === 'forge' || next === 'furnace' || next === 'altar' || next === 'relics' || next === 'boss') {
      station = next;
      merchantOpen = false;
      engine.activeTab = next === 'furnace' ? 'forge' : next;
      engine.floaters = [];
      scene3d.setStation(next);
    }
  }

  function performStrike() {
    const sw = engine.getSelectedSword();
    const wasFrenzy = !!(sw && engine.isFrenzyActiveOn(sw));
    const res = engine.strikeSelectedSword();
    if (res && res.ok) {
      const nowFrenzy = !!(sw && engine.isFrenzyActiveOn(sw));
      scene3d.triggerHammerStrike(res.outcome || 'success', wasFrenzy || nowFrenzy);
    }
    return res;
  }

  function performPreheat() {
    const res = engine.preheatSelectedSword();
    if (res && res.ok) {
      scene3d.triggerPreheat();
    }
    return res;
  }

  function performRingBell() {
    const res = engine.ringTributeBell();
    if (res && res.ok) {
      scene3d.triggerBellRing(!res.passed);
      if (res.bossStarted) {
        setStation('boss');
      }
    }
    return res;
  }

  function performBossAttack(useUltimate) {
    const res = engine.attackDragon(useUltimate);
    if (res && res.ok) {
      scene3d.triggerBossSlash(!!useUltimate);
    }
    return res;
  }

  // Expose debug / verification hook on browser
  if (typeof window !== 'undefined') {
    window.__FORGETAX__ = {
      engine,
      scene3d,
      hud,
      view,
      setStation,
      openMerchant: (open) => { merchantOpen = !!open; },
      performStrike,
      performPreheat,
      performRingBell,
      performBossAttack
    };
  }

  function handleHudAction(id, d) {
    if (id === 'toggle_mute') {
      sound.setMuted(!sound.muted);
      return;
    }
    if (id === 'cancel_sim_ad') {
      engine.cancelSimulatedAd();
      return;
    }

    // 4-Station camera switcher + Ghost Merchant
    if (id === 'station_furnace' || id === 'goto_furnace') { setStation('furnace'); sound.playClick(); return; }
    if (id === 'station_forge') { setStation('forge'); sound.playClick(); return; }
    if (id === 'station_altar') { setStation('altar'); sound.playClick(); return; }
    if (id === 'station_relics') { setStation('relics'); sound.playClick(); return; }
    if (id === 'open_merchant') { merchantOpen = !merchantOpen; sound.playClick(); return; }
    if (id === 'close_merchant') { merchantOpen = false; sound.playClick(); return; }

    // Day 1 Starter Relic 3-choose-1
    if (id === 'pick_starter') { engine.selectStarterRelic(d.relicId); return; }

    // Forging & Furnace
    if (id === 'strike') { performStrike(); return; }
    if (id === 'preheat') { performPreheat(); return; }
    if (id === 'select_sword') { engine.selectSword(d.swordId); return; }
    if (id === 'toggle_altar_selected') {
      const sw = engine.getSelectedSword();
      if (sw) engine.toggleSwordOnAltar(sw.id);
      return;
    }
    if (id === 'use_regret') { engine.useRegretClock(); return; }
    if (id === 'use_stardust') { engine.useCoolStardust(); return; }

    // Relic Vending Machine & 8-slot Rack
    if (id === 'buy_relic_open') { engine.openSwordPaymentForRelic(d.relicId); return; }
    if (id === 'toggle_pay_sword') { engine.togglePaymentSword(d.swordId); return; }
    if (id === 'close_pay_modal') { engine.swordPaymentModal = null; sound.playClick(); return; }
    if (id === 'confirm_pay_relic') {
      if (engine.swordPaymentModal) {
        engine.buyShopRelic(engine.swordPaymentModal.relicId, engine.swordPaymentModal.selectedIds);
      }
      return;
    }
    if (id === 'confirm_replace_relic') {
      if (engine.relicReplaceModal) {
        engine.buyShopRelic(
          engine.relicReplaceModal.relicId,
          engine.relicReplaceModal.paymentSwordIds,
          d.discardRelicId
        );
      }
      return;
    }
    if (id === 'close_replace_modal') { engine.relicReplaceModal = null; sound.playClick(); return; }
    if (id === 'reroll_gold') { engine.rerollRelicShop(false); return; }
    if (id === 'reroll_ad') { engine.rerollRelicShop(true); return; }

    // Shatter Rescue modal
    if (id === 'rescue_scale') { engine.rescueWithDragonScale(); return; }
    if (id === 'rescue_clock') { engine.useRegretClock(); return; }
    if (id === 'rescue_ad') { engine.rescueWithRewardedAd(); return; }
    if (id === 'confirm_shatter') { engine.confirmShatter(); return; }

    // Tribute Altar & Brass Bell
    if (id === 'toggle_altar') { engine.toggleSwordOnAltar(d.swordId); return; }
    if (id === 'ring_bell') { performRingBell(); return; }
    if (id === 'close_day_report') { engine.state.dayReport = null; sound.playClick(); return; }

    // Ghost Merchant
    if (id === 'buy_ghost') { engine.buyGhostItem(d.itemId); return; }

    // Day 24 Dragon Boss Finale
    if (id === 'boss_attack') { performBossAttack(false); return; }
    if (id === 'boss_ultimate') { performBossAttack(true); return; }
    if (id === 'boss_select_sword') { engine.selectBossSword(d.swordId); return; }
    if (id === 'retry_boss') { engine.startDragonBoss(); setStation('boss'); return; }
    if (id === 'continue_endless') { engine.continueEndlessMode(); setStation('forge'); return; }

    // Restart
    if (id === 'restart_run') {
      engine.restartRun();
      merchantOpen = false;
      setStation('forge');
      return;
    }
  }

  function handleTap(x, y) {
    sound.unlock();

    // 1. HUD hit-test first (modals, buttons, sword rack, camera tabs)
    const hit = hud.hitTest(x, y);
    if (hit) {
      handleHudAction(hit.id, hit.data || {});
      return;
    }

    // 2. If a modal is open, don't raycast through it into the 3D scene
    if (hud.hasBlockingModal()) return;

    // 3. Raycaster 3D object picking!
    const ndcX = (x / view.logicalW) * 2 - 1;
    const ndcY = -(y / view.logicalH) * 2 + 1;
    const pickId = scene3d.pickAt(ndcX, ndcY);

    if (pickId === 'anvil') {
      if (station !== 'forge') setStation('forge');
      else performStrike();
      return;
    }
    if (pickId === 'furnace') {
      if (station !== 'furnace') setStation('furnace');
      else performPreheat();
      return;
    }
    if (pickId === 'bell') {
      performRingBell();
      return;
    }
    if (pickId === 'altar') {
      if (station !== 'altar') {
        setStation('altar');
      } else {
        const sw = engine.getSelectedSword();
        if (sw) engine.toggleSwordOnAltar(sw.id);
      }
      return;
    }
    if (pickId && pickId.indexOf('relic_slot_') === 0) {
      const idx = parseInt(pickId.replace('relic_slot_', ''), 10);
      const slot = engine.state.shopRelics[idx];
      if (slot && !slot.bought) {
        engine.openSwordPaymentForRelic(slot.id);
      }
      return;
    }
    if (pickId === 'dragon_boss' && engine.state.boss && engine.state.boss.active) {
      performBossAttack(false);
      return;
    }
  }

  platform.bindInput(view, {
    onDown: (x, y) => handleTap(x, y),
    onMove: () => {},
    onUp: () => {}
  });

  let lastTs = Date.now();
  function loop() {
    const now = Date.now();
    const dt = Math.min(0.05, Math.max(0.001, (now - lastTs) / 1000));
    lastTs = now;

    engine.update(dt);
    if (engine.state.boss && engine.state.boss.active && station !== 'boss') {
      station = 'boss';
      scene3d.setStation('boss');
    } else if ((!engine.state.boss || !engine.state.boss.active) && station === 'boss') {
      station = 'forge';
      scene3d.setStation('forge');
    }

    scene3d.update(dt);
    hud.render(station, merchantOpen);
    scene3d.markHudDirty();
    scene3d.render();
    platform.requestFrame(loop);
  }
  platform.requestFrame(loop);

  return { engine, scene3d, hud, view };
}

module.exports = { startGame };
