'use strict';

const { SoundEngine } = require('./audio');
const { ForgeTaxEngine } = require('./engine');
const { ForgeTaxRenderer } = require('./renderer');

function startGame(platform) {
  const view = platform.createMainCanvas();
  if (!view) return null;

  const sound = new SoundEngine(platform);
  const engine = new ForgeTaxEngine(platform, sound);
  const renderer = new ForgeTaxRenderer(view, engine);

  // 暴露调试钩子（仅浏览器预览与自动化验收使用）
  if (typeof window !== 'undefined') {
    window.__FORGETAX__ = { engine, renderer, view };
  }

  function handleTap(x, y) {
    sound.unlock();
    const hit = renderer.hitTest(x, y);
    if (!hit) return;

    const id = hit.id;
    const d = hit.data || {};

    if (id === 'toggle_mute') {
      sound.setMuted(!sound.muted);
      return;
    }
    if (id === 'cancel_sim_ad') {
      engine.cancelSimulatedAd();
      return;
    }

    // 底部/快捷页签（切换页签时清空飘字与火花，避免遮挡目标页）
    if (id === 'tab_forge' || id === 'tab_relics' || id === 'tab_altar' || id === 'tab_merchant') {
      engine.activeTab = id.replace('tab_', '');
      engine.floaters = [];
      engine.particles = [];
      sound.playClick();
      return;
    }

    // 初始三选一遗物
    if (id === 'pick_starter') {
      engine.selectStarterRelic(d.relicId);
      return;
    }

    // 打铁主界面
    if (id === 'strike') {
      engine.strikeSelectedSword();
      return;
    }
    if (id === 'preheat') {
      engine.preheatSelectedSword();
      return;
    }
    if (id === 'select_sword') {
      engine.selectSword(d.swordId);
      return;
    }
    if (id === 'toggle_altar_selected') {
      const sw = engine.getSelectedSword();
      if (sw) engine.toggleSwordOnAltar(sw.id);
      return;
    }
    if (id === 'use_regret') {
      engine.useRegretClock();
      return;
    }
    if (id === 'use_stardust') {
      engine.useCoolStardust();
      return;
    }

    // 遗物售卖机 & 遗物架
    if (id === 'inspect_relic') {
      engine.inspectedRelicId = (engine.inspectedRelicId === d.relicId) ? null : d.relicId;
      sound.playClick();
      return;
    }
    if (id === 'buy_relic_open') {
      engine.openSwordPaymentForRelic(d.relicId);
      return;
    }
    if (id === 'toggle_pay_sword') {
      engine.togglePaymentSword(d.swordId);
      return;
    }
    if (id === 'close_pay_modal') {
      engine.swordPaymentModal = null;
      sound.playClick();
      return;
    }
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
    if (id === 'close_replace_modal') {
      engine.relicReplaceModal = null;
      sound.playClick();
      return;
    }
    if (id === 'reroll_gold') {
      engine.rerollRelicShop(false);
      return;
    }
    if (id === 'reroll_ad') {
      engine.rerollRelicShop(true);
      return;
    }

    // 碎剑挽回弹窗
    if (id === 'rescue_scale') { engine.rescueWithDragonScale(); return; }
    if (id === 'rescue_clock') { engine.useRegretClock(); return; }
    if (id === 'rescue_ad') { engine.rescueWithRewardedAd(); return; }
    if (id === 'confirm_shatter') { engine.confirmShatter(); return; }

    // 贡台 & 贡铃
    if (id === 'toggle_altar') { engine.toggleSwordOnAltar(d.swordId); return; }
    if (id === 'ring_bell') { engine.ringTributeBell(); return; }
    if (id === 'close_day_report') { engine.state.dayReport = null; sound.playClick(); return; }

    // 幽灵商人
    if (id === 'buy_ghost') { engine.buyGhostItem(d.itemId); return; }

    // 屠龙终局战
    if (id === 'boss_attack') { engine.attackDragon(false); return; }
    if (id === 'boss_ultimate') { engine.attackDragon(true); return; }
    if (id === 'boss_select_sword') { engine.selectBossSword(d.swordId); return; }
    if (id === 'retry_boss') { engine.startDragonBoss(); return; }
    if (id === 'continue_endless') { engine.continueEndlessMode(); return; }

    // 重开
    if (id === 'restart_run') { engine.restartRun(); return; }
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
    renderer.render(dt);
    platform.requestFrame(loop);
  }
  platform.requestFrame(loop);

  return { engine, renderer, view };
}

module.exports = { startGame };
