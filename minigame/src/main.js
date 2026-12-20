'use strict';

const { SoundEngine } = require('./audio');
const { ForgeEngine } = require('./engine');
const { ForgeRenderer } = require('./renderer');

function startGame(platform) {
  const view = platform.createMainCanvas();
  if (!view) {
    throw new Error('Failed to create main canvas');
  }

  const audio = new SoundEngine(platform);
  const engine = new ForgeEngine({ platform, audio });
  const renderer = new ForgeRenderer(view, engine, null);

  platform.loadImage('assets/avatar.jpg', (img) => {
    renderer.setAvatar(img);
  });

  // 供自动化测试或调试读取状态（只读句柄）
  if (typeof window !== 'undefined') {
    window.__TIEJIANG_GAME__ = { engine, renderer, view };
  }

  let dragStart = null;
  let lastMove = null;
  let isSlashing = false;

  function handleAction(hit, x, y) {
    if (!hit) return;
    const act = hit.action;
    if (act === 'noop') return;

    if (act === 'bellows') {
      engine.pumpBellows();
    } else if (act === 'hammer') {
      engine.strikeHammer();
    } else if (act === 'sell') {
      engine.sellCurrentSword();
    } else if (act === 'switchTab') {
      audio.playClick();
      engine.activeTab = hit.payload;
      engine.floatingTexts = [];
      engine.particles = [];
      if (hit.payload === 'trial' && engine.trial.targets.length === 0) {
        engine.enterTrialWithTier(engine.swordTier || engine.bestTier || 1);
      }
    } else if (act === 'openTrial') {
      audio.playClick();
      engine.enterTrialWithTier(engine.swordTier || engine.bestTier || 1);
    } else if (act === 'deliverCommission') {
      engine.deliverCommission(hit.payload);
    } else if (act === 'setMasterySub') {
      audio.playClick();
      engine.masterySubTab = hit.payload;
    } else if (act === 'buyUpgrade') {
      engine.buyUpgrade(hit.payload);
    } else if (act === 'openCodexDetail') {
      audio.playClick();
      engine.selectedCodexTier = hit.payload;
    } else if (act === 'closeCodex') {
      audio.playClick();
      engine.selectedCodexTier = null;
    } else if (act === 'enterTrialTier') {
      audio.playClick();
      engine.enterTrialWithTier(hit.payload);
    } else if (act === 'trialSwitch') {
      audio.playClick();
      const maxT = Math.max(1, engine.bestTier || 1);
      let next = engine.trial.selectedTier + hit.payload;
      if (next < 1) next = maxT;
      if (next > maxT) next = 1;
      engine.trial.selectedTier = next;
    } else if (act === 'settleDay') {
      engine.settleDay(false);
    } else if (act === 'closeDaySummary') {
      audio.playClick();
      engine.closeDaySummary();
    } else if (act === 'openGhost') {
      audio.playClick();
      engine.openGhostShop();
    } else if (act === 'buyGhostItem') {
      engine.buyGhostItem(hit.payload);
    } else if (act === 'closeGhost') {
      audio.playClick();
      engine.ghostShop.open = false;
    } else if (act === 'rescueScale') {
      engine.rescueWithScale();
    } else if (act === 'rescueAd') {
      engine.rescueWithAd();
    } else if (act === 'acceptShatter') {
      engine.acceptShatter();
    } else if (act === 'toggleMute') {
      audio.setMuted(!audio.muted);
      if (!audio.muted) audio.playClick();
    } else if (act === 'trialArena') {
      isSlashing = true;
      dragStart = { x, y };
      lastMove = { x, y };
    }
  }

  platform.bindInput(view, {
    onDown(x, y) {
      audio.unlock();
      isSlashing = false;
      dragStart = null;
      const hit = renderer.hitTest(x, y);
      handleAction(hit, x, y);
    },
    onMove(x, y) {
      if (isSlashing && engine.activeTab === 'trial') {
        if (lastMove && Math.hypot(x - lastMove.x, y - lastMove.y) > 42) {
          engine.performTrialSlash(lastMove.x, lastMove.y, x, y);
          lastMove = { x, y };
        }
      }
    },
    onUp(x, y) {
      if (isSlashing && engine.activeTab === 'trial' && dragStart) {
        engine.performTrialSlash(dragStart.x, dragStart.y, x || dragStart.x, y || dragStart.y);
      }
      isSlashing = false;
      dragStart = null;
      lastMove = null;
    }
  });

  let lastTime = Date.now();
  function loop() {
    const now = Date.now();
    const dt = (now - lastTime) / 1000;
    lastTime = now;

    engine.update(dt);
    renderer.render();
    platform.requestFrame(loop);
  }
  platform.requestFrame(loop);

  return { engine, renderer, view };
}

module.exports = { startGame };
