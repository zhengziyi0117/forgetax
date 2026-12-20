'use strict';

const DATA = require('./data');

function roundRect(ctx, x, y, w, h, r) {
  const rad = Math.min(r || 8, w / 2, h / 2);
  ctx.beginPath();
  ctx.moveTo(x + rad, y);
  ctx.lineTo(x + w - rad, y);
  ctx.quadraticCurveTo(x + w, y, x + w, y + rad);
  ctx.lineTo(x + w, y + h - rad);
  ctx.quadraticCurveTo(x + w, y + h, x + w - rad, y + h);
  ctx.lineTo(x + rad, y + h);
  ctx.quadraticCurveTo(x, y + h, x, y + h - rad);
  ctx.lineTo(x, y + rad);
  ctx.quadraticCurveTo(x, y, x + rad, y);
  ctx.closePath();
}

function drawTextEllipsis(ctx, text, x, y, maxW) {
  const s = String(text || '');
  if (ctx.measureText(s).width <= maxW) {
    ctx.fillText(s, x, y);
    return;
  }
  let cut = s;
  while (cut.length > 1 && ctx.measureText(cut + '…').width > maxW) {
    cut = cut.slice(0, -1);
  }
  ctx.fillText(cut + '…', x, y);
}

function wrapText(ctx, text, x, y, maxW, lineH, maxLines) {
  const s = String(text || '');
  let line = '';
  let cy = y;
  let count = 0;
  for (let i = 0; i < s.length; i++) {
    const test = line + s[i];
    if (ctx.measureText(test).width > maxW && line.length > 0) {
      count++;
      if (maxLines && count >= maxLines) {
        drawTextEllipsis(ctx, line, x, cy, maxW);
        return;
      }
      ctx.fillText(line, x, cy);
      line = s[i];
      cy += lineH;
    } else {
      line = test;
    }
  }
  if (line) ctx.fillText(line, x, cy);
}

class Hud2D {
  constructor(platform, view, engine) {
    this.platform = platform;
    this.view = view;
    this.engine = engine;
    this.hits = [];
    this.merchantOpen = false;
    this.dpr = Math.min(view.dpr || 2, 2);
    this.canvas = platform.createOffscreenCanvas(
      Math.round(view.logicalW * this.dpr),
      Math.round(view.logicalH * this.dpr)
    );
    this.ctx = this.canvas.getContext('2d');
  }

  resize() {
    this.dpr = Math.min(this.view.dpr || 2, 2);
    const nw = Math.max(1, Math.round(this.view.logicalW * this.dpr));
    const nh = Math.max(1, Math.round(this.view.logicalH * this.dpr));
    if (this.canvas.width !== nw || this.canvas.height !== nh) {
      this.canvas.width = nw;
      this.canvas.height = nh;
    }
  }

  addHit(id, x, y, w, h, data) {
    this.hits.push({ id, x, y, w, h, data: data || null });
  }

  hitTest(x, y) {
    for (let i = this.hits.length - 1; i >= 0; i--) {
      const b = this.hits[i];
      if (x >= b.x && x <= b.x + b.w && y >= b.y && y <= b.y + b.h) {
        return b;
      }
    }
    return null;
  }

  hasBlockingModal() {
    const st = this.engine.state;
    return !!(
      this.engine.simAd ||
      st.starterRelicChoices ||
      st.pendingShatter ||
      this.engine.swordPaymentModal ||
      this.engine.relicReplaceModal ||
      (this.merchantOpen && st.ghostMerchant && st.ghostMerchant.active) ||
      st.dayReport ||
      st.gameOver ||
      (st.boss && (st.boss.victory || st.boss.defeat))
    );
  }

  render(station, merchantOpen) {
    const ctx = this.ctx;
    const W = this.view.logicalW;
    const H = this.view.logicalH;
    this.hits = [];
    this.merchantOpen = !!merchantOpen;

    ctx.save();
    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
    ctx.clearRect(0, 0, W, H);
    ctx.textBaseline = 'middle';

    const st = this.engine.state;
    if (this.engine.flashAlpha > 0.01) {
      ctx.save();
      ctx.globalAlpha = Math.min(0.24, this.engine.flashAlpha);
      ctx.fillStyle = this.engine.flashColor || '#fde047';
      ctx.fillRect(0, 0, W, H);
      ctx.restore();
    }

    const blocking = this.hasBlockingModal();

    if (st.boss && st.boss.active) {
      this._drawBossHud(ctx, W, H);
    } else {
      this._drawTopBar(ctx, W, station);
      if (!blocking) {
        if (station === 'relics') {
          this._drawRelicsFocusBar(ctx, W, H);
        } else {
          this._drawForgeTaxProbBoard(ctx, W);
        }
        this._drawBottomDock(ctx, W, H, station);
      }
    }

    // Modals
    if (st.starterRelicChoices) {
      this._drawStarterRelicModal(ctx, W, H);
    } else if (st.pendingShatter) {
      this._drawShatterRescueModal(ctx, W, H);
    } else if (this.engine.relicReplaceModal) {
      this._drawRelicReplaceModal(ctx, W, H);
    } else if (this.engine.swordPaymentModal) {
      this._drawSwordPayModal(ctx, W, H);
    } else if (this.merchantOpen && st.ghostMerchant && st.ghostMerchant.active) {
      this._drawGhostMerchantModal(ctx, W, H);
    } else if (st.dayReport) {
      this._drawDayReportModal(ctx, W, H);
    } else if (st.boss && (st.boss.victory || st.boss.defeat)) {
      this._drawBossResultModal(ctx, W, H);
    } else if (st.gameOver) {
      this._drawGameOverModal(ctx, W, H);
    }

    if (this.engine.simAd) {
      this._drawSimulatedAdModal(ctx, W, H);
    }

    if (this.engine.toast && this.engine.toastTimer > 0) {
      this._drawToast(ctx, W);
    }

    ctx.restore();
  }

  _drawTopBar(ctx, W, station) {
    const st = this.engine.state;
    const topY = this.view.topSafe || 0;
    const ls = this.view.leftSafe || 0;
    const rs = this.view.rightSafe || 0;
    const barH = 42;

    const grad = ctx.createLinearGradient(0, topY, 0, topY + barH);
    grad.addColorStop(0, 'rgba(9, 11, 18, 0.86)');
    grad.addColorStop(1, 'rgba(9, 11, 18, 0.62)');
    ctx.fillStyle = grad;
    ctx.fillRect(0, 0, W, topY + barH);
    ctx.fillStyle = 'rgba(251, 191, 36, 0.22)';
    ctx.fillRect(0, topY + barH - 1, W, 1);

    const cy = topY + barH / 2;

    // Day pill
    const dx = 12 + ls;
    roundRect(ctx, dx, cy - 13, 98, 26, 7);
    ctx.fillStyle = 'rgba(30, 41, 59, 0.85)';
    ctx.fill();
    ctx.strokeStyle = 'rgba(251, 191, 36, 0.45)';
    ctx.lineWidth = 1;
    ctx.stroke();
    ctx.fillStyle = '#fde68a';
    ctx.font = 'bold 12px sans-serif';
    ctx.textAlign = 'center';
    const dayTxt = st.endlessMode ? ('无尽 D' + st.day) : ('第 ' + st.day + '/24 天');
    ctx.fillText(dayTxt, dx + 49, cy);

    // 3 Dragon Rage orbs
    const rx = dx + 110;
    ctx.fillStyle = '#94a3b8';
    ctx.font = '11px sans-serif';
    ctx.textAlign = 'left';
    ctx.fillText('龙怒', rx, cy);
    for (let i = 0; i < 3; i++) {
      const ox = rx + 34 + i * 16;
      const lit = i < (st.dragonRage || 0);
      ctx.beginPath();
      ctx.arc(ox, cy, 5.5, 0, Math.PI * 2);
      ctx.fillStyle = lit ? '#ef4444' : 'rgba(51, 65, 85, 0.72)';
      ctx.fill();
      ctx.strokeStyle = lit ? '#fca5a5' : 'rgba(148, 163, 184, 0.4)';
      ctx.lineWidth = 1.2;
      ctx.stroke();
    }

    // Gold pill
    const gx = rx + 90;
    roundRect(ctx, gx, cy - 13, 108, 26, 7);
    ctx.fillStyle = 'rgba(42, 30, 14, 0.82)';
    ctx.fill();
    ctx.strokeStyle = 'rgba(245, 158, 11, 0.42)';
    ctx.stroke();
    ctx.fillStyle = '#fbbf24';
    ctx.font = 'bold 12px sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText('🪙 ' + DATA.formatGold(st.gold) + ' G', gx + 54, cy);

    // Center Tribute Progress Bar
    const sum = this.engine.getAltarSummary();
    const ratio = Math.min(1, sum.totalValue / Math.max(1, sum.target));
    const met = sum.met;
    const pbW = Math.min(280, Math.max(190, W * 0.28));
    const pbX = (W - pbW) / 2;
    const pbY = cy - 12;

    roundRect(ctx, pbX, pbY, pbW, 24, 12);
    ctx.fillStyle = 'rgba(15, 23, 42, 0.88)';
    ctx.fill();
    ctx.strokeStyle = met ? 'rgba(52, 211, 153, 0.85)' : 'rgba(245, 158, 11, 0.45)';
    ctx.lineWidth = 1.2;
    ctx.stroke();

    if (ratio > 0.01) {
      ctx.save();
      roundRect(ctx, pbX + 2, pbY + 2, (pbW - 4) * ratio, 20, 10);
      ctx.fillStyle = met ? 'rgba(16, 185, 129, 0.72)' : 'rgba(217, 119, 6, 0.68)';
      ctx.fill();
      ctx.restore();
    }
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 11.5px sans-serif';
    ctx.textAlign = 'center';
    const tribText = '贡台 ' + DATA.formatGold(sum.totalValue) + ' / ' + DATA.formatGold(sum.target) + ' G' + (met ? ' ✓' : '');
    drawTextEllipsis(ctx, tribText, pbX + pbW / 2, cy, pbW - 14);

    // Right controls: Mute + Back to Panorama + Ghost Merchant
    let rightCursor = W - 12 - rs;

    rightCursor -= 30;
    roundRect(ctx, rightCursor, cy - 13, 30, 26, 7);
    ctx.fillStyle = 'rgba(30, 41, 59, 0.82)';
    ctx.fill();
    ctx.strokeStyle = 'rgba(148, 163, 184, 0.32)';
    ctx.stroke();
    ctx.fillStyle = '#e2e8f0';
    ctx.font = '13px sans-serif';
    ctx.textAlign = 'center';
    const isMuted = !!(this.engine.sound && this.engine.sound.muted);
    ctx.fillText(isMuted ? '🔇' : '🔊', rightCursor + 15, cy);
    this.addHit('toggle_mute', rightCursor, cy - 13, 30, 26);

    if (station === 'relics') {
      rightCursor -= 96;
      roundRect(ctx, rightCursor, cy - 13, 88, 26, 7);
      ctx.fillStyle = 'rgba(217, 119, 6, 0.90)';
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 11.5px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText('← 返回全景', rightCursor + 44, cy);
      this.addHit('goto_panorama', rightCursor, cy - 13, 88, 26);
    }

    if (st.ghostMerchant && st.ghostMerchant.active) {
      rightCursor -= 104;
      roundRect(ctx, rightCursor, cy - 13, 96, 26, 7);
      ctx.fillStyle = 'rgba(8, 145, 178, 0.88)';
      ctx.fill();
      ctx.strokeStyle = '#67e8f9';
      ctx.stroke();
      ctx.fillStyle = '#ecfeff';
      ctx.font = 'bold 11.5px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText('👻 幽灵商人', rightCursor + 48, cy);
      this.addHit('open_merchant', rightCursor, cy - 13, 96, 26);
    }
  }

  _drawForgeTaxProbBoard(ctx, W) {
    const sw = this.engine.getSelectedSword();
    if (!sw) return;
    const tickets = this.engine.getEffectiveTickets(sw);
    if (!tickets) return;

    const val = this.engine.getSwordValue(sw);
    const inFrenzy = this.engine.isFrenzyActiveOn(sw);
    const reqPips = this.engine.getFrenzyRequiredPips();
    const topY = (this.view.topSafe || 0) + 50;
    const ls = this.view.leftSafe || 0;

    if (inFrenzy && this.engine.state.frenzy) {
      const bw = 276;
      const bx = (W - bw) / 2;
      roundRect(ctx, bx, topY, bw, 28, 14);
      ctx.fillStyle = 'rgba(180, 83, 9, 0.92)';
      ctx.fill();
      ctx.strokeStyle = '#fde047';
      ctx.lineWidth = 1.6;
      ctx.stroke();
      ctx.fillStyle = '#fef9c3';
      ctx.font = 'bold 13px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText('⚡ 入神狂敲 · 破坏 0% · ' + this.engine.state.frenzy.timeLeft.toFixed(1) + 's', W / 2, topY + 14);
    }

    const bx = 12 + ls;
    const by = topY;
    const bw = 304;
    const bh = 86;

    roundRect(ctx, bx, by, bw, bh, 10);
    ctx.fillStyle = inFrenzy ? 'rgba(42, 24, 6, 0.82)' : 'rgba(12, 14, 22, 0.76)';
    ctx.fill();
    ctx.strokeStyle = inFrenzy ? '#facc15' : 'rgba(148, 163, 184, 0.28)';
    ctx.lineWidth = inFrenzy ? 1.6 : 1;
    ctx.stroke();

    ctx.textAlign = 'left';
    ctx.fillStyle = '#f8fafc';
    ctx.font = 'bold 13px sans-serif';
    const swTitle = DATA.getSwordTierName ? DATA.getSwordTierName(sw.level) : (sw.name || '铸铁长剑');
    drawTextEllipsis(ctx, swTitle, bx + 10, by + 16, 160);

    ctx.fillStyle = sw.level >= 15 ? '#f43f5e' : (sw.level >= 8 ? '#fbbf24' : '#38bdf8');
    ctx.font = 'bold 14px sans-serif';
    ctx.textAlign = 'right';
    ctx.fillText('+' + sw.level, bx + bw - 10, by + 16);

    ctx.textAlign = 'left';
    ctx.fillStyle = '#fde047';
    ctx.font = 'bold 12px sans-serif';
    let valStr = DATA.formatGold(val) + ' G';
    if (sw.preheatLeft > 0) valStr += ' · 🔥预热' + sw.preheatLeft;
    if (sw.onAltar) valStr += ' · ⚖贡台';
    ctx.fillText(valStr, bx + 10, by + 34);

    // 10-pip Frenzy bar
    const pipW = 7;
    const pipGap = 2.5;
    const totalPipW = reqPips * (pipW + pipGap) - pipGap;
    const pipStartX = bx + bw - 10 - totalPipW;
    const charges = inFrenzy ? reqPips : (sw.frenzyPips || 0);
    for (let i = 0; i < reqPips; i++) {
      ctx.fillStyle = i < charges ? (inFrenzy ? '#fde047' : '#f59e0b') : 'rgba(71, 85, 105, 0.55)';
      ctx.fillRect(pipStartX + i * (pipW + pipGap), by + 30, pipW, 7);
    }

    const maintainVal = tickets.maintain !== undefined ? tickets.maintain : (tickets.hold || 0);
    const items = [
      { label: '破坏', pct: (tickets.shatter || 0) / 10, color: '#f87171' },
      { label: '损伤', pct: tickets.damage / 10, color: '#fb923c' },
      { label: '维持', pct: maintainVal / 10, color: '#94a3b8' },
      { label: '成功', pct: tickets.success / 10, color: '#4ade80' },
      { label: '大成', pct: tickets.great / 10, color: '#facc15' }
    ];
    const colW = (bw - 16) / 5;
    for (let i = 0; i < 5; i++) {
      const cx = bx + 8 + i * colW + colW / 2;
      ctx.textAlign = 'center';
      ctx.fillStyle = '#94a3b8';
      ctx.font = '10px sans-serif';
      ctx.fillText(items[i].label, cx, by + 51);
      ctx.fillStyle = items[i].color;
      ctx.font = 'bold 11.5px sans-serif';
      ctx.fillText(items[i].pct.toFixed(1) + '%', cx, by + 65);
    }

    const barX = bx + 8;
    const barY = by + 75;
    const barW = bw - 16;
    let curX = barX;
    for (let i = 0; i < 5; i++) {
      const segW = (items[i].pct / 100) * barW;
      if (segW > 0.5) {
        ctx.fillStyle = items[i].color;
        ctx.fillRect(curX, barY, segW, 4);
        curX += segW;
      }
    }

    const relics = this.engine.state.relics || [];
    if (relics.length > 0) {
      const ry = by + bh + 6;
      roundRect(ctx, bx, ry, bw, 22, 6);
      ctx.fillStyle = 'rgba(12, 14, 22, 0.64)';
      ctx.fill();
      ctx.fillStyle = '#cbd5e1';
      ctx.font = '10.5px sans-serif';
      ctx.textAlign = 'left';
      const names = relics.map((id) => (DATA.RELIC_MAP[id] ? DATA.RELIC_MAP[id].name : id)).join(' · ');
      drawTextEllipsis(ctx, '🏺 遗物(' + relics.length + '/' + DATA.MAX_RELIC_SLOTS + '): ' + names, bx + 8, ry + 11, bw - 16);
    }
  }

  _drawRelicsFocusBar(ctx, W, H) {
    const st = this.engine.state;
    const dockH = 60 + (this.view.bottomSafe || 0);
    const barH = 104;
    const y0 = H - dockH - barH - 8;
    const ls = this.view.leftSafe || 0;
    const rs = this.view.rightSafe || 0;
    const x0 = 16 + ls;
    const totalW = W - 32 - ls - rs;

    roundRect(ctx, x0, y0, totalW, barH, 12);
    ctx.fillStyle = 'rgba(10, 13, 22, 0.86)';
    ctx.fill();
    ctx.strokeStyle = 'rgba(251, 191, 36, 0.42)';
    ctx.lineWidth = 1.2;
    ctx.stroke();

    ctx.textAlign = 'left';
    ctx.fillStyle = '#fde68a';
    ctx.font = 'bold 12px sans-serif';
    ctx.fillText('🏺 遗物售卖机（投入任意 1 把实体剑 = 1 剑币 · 已装备 ' + st.relics.length + '/' + DATA.MAX_RELIC_SLOTS + '）', x0 + 12, y0 + 15);

    const rerollCost = this.engine.getRerollCost();
    const rbx = x0 + totalW - 178;
    roundRect(ctx, rbx, y0 + 4, 84, 22, 6);
    ctx.fillStyle = st.gold >= rerollCost ? 'rgba(217, 119, 6, 0.88)' : 'rgba(51, 65, 85, 0.65)';
    ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 10.5px sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText('🔄 刷新 ' + rerollCost + 'G', rbx + 42, y0 + 15);
    this.addHit('reroll_gold', rbx, y0 + 4, 84, 22);

    const abx = x0 + totalW - 88;
    roundRect(ctx, abx, y0 + 4, 78, 22, 6);
    ctx.fillStyle = st.adRerollUsedToday ? 'rgba(51, 65, 85, 0.5)' : 'rgba(14, 165, 233, 0.88)';
    ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.fillText(st.adRerollUsedToday ? '今日已刷' : '📺 免费刷', abx + 39, y0 + 15);
    if (!st.adRerollUsedToday) this.addHit('reroll_ad', abx, y0 + 4, 78, 22);

    const gap = 10;
    const cw = (totalW - 24 - gap * 2) / 3;
    const cy = y0 + 30;
    const ch = 66;
    const slots = st.shopRelics || [];
    for (let i = 0; i < 3; i++) {
      const slot = slots[i];
      const cx = x0 + 12 + i * (cw + gap);
      roundRect(ctx, cx, cy, cw, ch, 8);
      if (!slot || slot.bought) {
        ctx.fillStyle = 'rgba(30, 41, 59, 0.45)';
        ctx.fill();
        ctx.fillStyle = '#64748b';
        ctx.font = '12px sans-serif';
        ctx.textAlign = 'center';
        ctx.fillText('已售罄', cx + cw / 2, cy + ch / 2);
        continue;
      }
      const def = DATA.RELIC_MAP[slot.id];
      const rarColor = def && def.rarity === 'legendary' ? '#f59e0b' : (def && def.rarity === 'rare' ? '#38bdf8' : '#94a3b8');
      ctx.fillStyle = 'rgba(22, 28, 42, 0.92)';
      ctx.fill();
      ctx.strokeStyle = rarColor;
      ctx.lineWidth = 1.2;
      ctx.stroke();

      ctx.textAlign = 'left';
      ctx.fillStyle = rarColor;
      ctx.font = 'bold 12px sans-serif';
      drawTextEllipsis(ctx, (def ? def.name : slot.id), cx + 8, cy + 15, cw - 82);

      roundRect(ctx, cx + cw - 72, cy + 6, 64, 20, 5);
      ctx.fillStyle = 'rgba(217, 119, 6, 0.92)';
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 10.5px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText('⚔ ' + (def && def.cost ? def.cost : 1) + ' 剑币', cx + cw - 40, cy + 16);

      ctx.textAlign = 'left';
      ctx.fillStyle = '#cbd5e1';
      ctx.font = '10.5px sans-serif';
      wrapText(ctx, def ? def.desc : '', cx + 8, cy + 34, cw - 16, 14, 2);

      this.addHit('buy_relic_open', cx, cy, cw, ch, { relicId: slot.id });
    }
  }

  _drawBottomDock(ctx, W, H, station) {
    const st = this.engine.state;
    const bs = this.view.bottomSafe || 0;
    const ls = this.view.leftSafe || 0;
    const rs = this.view.rightSafe || 0;
    const dockH = 60;
    const y0 = H - dockH - bs;

    const grad = ctx.createLinearGradient(0, y0, 0, H);
    grad.addColorStop(0, 'rgba(9, 11, 18, 0.84)');
    grad.addColorStop(1, 'rgba(9, 11, 18, 0.96)');
    ctx.fillStyle = grad;
    ctx.fillRect(0, y0, W, dockH + bs);
    ctx.fillStyle = 'rgba(251, 191, 36, 0.24)';
    ctx.fillRect(0, y0, W, 1);

    // Left Half: Sword Rack Pills
    const swords = st.swords || [];
    const sel = this.engine.getSelectedSword();
    const rackX = 12 + ls;
    const rackW = Math.floor(W * 0.45) - ls;
    const maxShow = Math.min(swords.length, 6);
    if (maxShow === 0) {
      ctx.fillStyle = '#94a3b8';
      ctx.font = '12px sans-serif';
      ctx.textAlign = 'left';
      ctx.fillText('暂无剑胚 — 点击摇铃进入次日', rackX + 6, y0 + dockH / 2);
    } else {
      const gap = 6;
      const cardW = Math.min(92, Math.floor((rackW - gap * (maxShow - 1)) / maxShow));
      for (let i = 0; i < maxShow; i++) {
        const sw = swords[i];
        const cx = rackX + i * (cardW + gap);
        const cy = y0 + 7;
        const ch = dockH - 14;
        const isSel = sel && sel.id === sw.id;

        roundRect(ctx, cx, cy, cardW, ch, 8);
        ctx.fillStyle = isSel ? 'rgba(180, 83, 9, 0.44)' : (sw.onAltar ? 'rgba(16, 185, 129, 0.22)' : 'rgba(30, 41, 59, 0.80)');
        ctx.fill();
        ctx.strokeStyle = isSel ? '#fbbf24' : (sw.onAltar ? '#34d399' : 'rgba(148, 163, 184, 0.28)');
        ctx.lineWidth = isSel ? 1.8 : 1;
        ctx.stroke();

        ctx.textAlign = 'left';
        ctx.fillStyle = '#f8fafc';
        ctx.font = 'bold 12px sans-serif';
        ctx.fillText('+' + sw.level, cx + 6, cy + 14);

        let badge = '';
        if (sw.preheatLeft > 0) badge += '🔥';
        if (sw.onAltar) badge += '⚖';
        if (badge) {
          ctx.textAlign = 'right';
          ctx.font = '11px sans-serif';
          ctx.fillText(badge, cx + cardW - 5, cy + 14);
        }

        ctx.textAlign = 'left';
        ctx.fillStyle = '#fde047';
        ctx.font = '10.5px sans-serif';
        ctx.fillText(DATA.formatGold(this.engine.getSwordValue(sw)) + 'G', cx + 6, cy + 33);

        this.addHit('select_sword', cx, cy, cardW, ch, { swordId: sw.id });
      }
    }

    // Right Half: Direct Action Buttons + Consumables
    const actRight = W - 12 - rs;
    const isFrenzy = !!(sel && this.engine.isFrenzyActiveOn(sel));
    const canPreheat = !!(sel && !sel.hasBeenStruck && !sel.preheated);
    const sum = this.engine.getAltarSummary();
    const items = st.items || {};

    const buttons = [];
    if (items.regret_clock > 0 && st.prevStrikeSnapshot) {
      buttons.push({ id: 'use_regret', label: '⏱发条×' + items.regret_clock, w: 68, bg: 'rgba(124, 58, 237, 0.88)', border: '#c4b5fd' });
    }
    if (items.cool_stardust > 0) {
      buttons.push({ id: 'use_stardust', label: '✨星屑×' + items.cool_stardust, w: 68, bg: 'rgba(14, 165, 233, 0.88)', border: '#7dd3fc' });
    }

    buttons.push(
      {
        id: 'preheat',
        label: '🔥 预热',
        w: 68,
        bg: canPreheat ? 'rgba(234, 88, 12, 0.90)' : 'rgba(51, 65, 85, 0.55)',
        border: canPreheat ? '#fdba74' : 'rgba(148,163,184,0.2)'
      },
      {
        id: 'strike',
        label: isFrenzy ? '⚡ 狂敲!' : '🔨 落锤',
        w: 88,
        bg: isFrenzy ? 'rgba(234, 179, 8, 0.96)' : (sel ? 'rgba(217, 119, 6, 0.92)' : 'rgba(51, 65, 85, 0.55)'),
        border: isFrenzy ? '#fef08a' : '#fcd34d',
        textCol: isFrenzy ? '#1e1b4b' : '#ffffff'
      },
      {
        id: 'toggle_altar_selected',
        label: (sel && sel.onAltar) ? '⚖ 取回' : '⚖ 贡台',
        w: 68,
        bg: (sel && sel.onAltar) ? 'rgba(16, 185, 129, 0.88)' : 'rgba(51, 65, 85, 0.82)',
        border: (sel && sel.onAltar) ? '#6ee7b7' : 'rgba(148,163,184,0.35)'
      },
      {
        id: 'ring_bell',
        label: '🔔 摇铃',
        w: 70,
        bg: sum.met ? 'rgba(16, 185, 129, 0.92)' : 'rgba(185, 28, 28, 0.80)',
        border: sum.met ? '#a7f3d0' : '#fca5a5'
      },
      {
        id: station === 'relics' ? 'goto_panorama' : 'goto_relics',
        label: station === 'relics' ? '← 全景' : '🏺 遗物',
        w: 68,
        bg: station === 'relics' ? 'rgba(217, 119, 6, 0.90)' : 'rgba(67, 56, 202, 0.88)',
        border: station === 'relics' ? '#fde68a' : '#a5b4fc'
      }
    );

    const gap = 6;
    let totalBtnW = -gap;
    for (let i = 0; i < buttons.length; i++) totalBtnW += buttons[i].w + gap;
    let bx = actRight - totalBtnW;
    const by = y0 + 10;
    const bh = dockH - 20;

    for (let i = 0; i < buttons.length; i++) {
      const b = buttons[i];
      roundRect(ctx, bx, by, b.w, bh, 9);
      ctx.fillStyle = b.bg;
      ctx.fill();
      ctx.strokeStyle = b.border;
      ctx.lineWidth = 1.2;
      ctx.stroke();
      ctx.fillStyle = b.textCol || '#ffffff';
      ctx.font = 'bold 12px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText(b.label, bx + b.w / 2, by + bh / 2);
      this.addHit(b.id, bx, by, b.w, bh);
      bx += b.w + gap;
    }
  }

  _drawBossHud(ctx, W, H) {
    const st = this.engine.state;
    const b = st.boss;
    const topY = (this.view.topSafe || 0) + 10;
    const ls = this.view.leftSafe || 0;
    const rs = this.view.rightSafe || 0;

    const bw = Math.min(540, W - 120);
    const bx = (W - bw) / 2;
    roundRect(ctx, bx, topY, bw, 46, 12);
    ctx.fillStyle = 'rgba(15, 10, 16, 0.84)';
    ctx.fill();
    ctx.strokeStyle = 'rgba(239, 68, 68, 0.75)';
    ctx.lineWidth = 1.5;
    ctx.stroke();

    ctx.textAlign = 'left';
    ctx.fillStyle = '#fca5a5';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText('🐉 终局屠龙战 · 契约古龙（阶段 ' + (b.phase || 1) + '）', bx + 14, topY + 15);
    ctx.textAlign = 'right';
    ctx.fillStyle = '#ffffff';
    ctx.fillText(Math.max(0, Math.round(b.hp)) + ' / ' + b.maxHp, bx + bw - 14, topY + 15);

    const hpPct = Math.max(0, Math.min(1, b.hp / Math.max(1, b.maxHp)));
    roundRect(ctx, bx + 14, topY + 26, bw - 28, 12, 6);
    ctx.fillStyle = 'rgba(51, 20, 24, 0.9)';
    ctx.fill();
    if (hpPct > 0) {
      roundRect(ctx, bx + 14, topY + 26, (bw - 28) * hpPct, 12, 6);
      ctx.fillStyle = '#ef4444';
      ctx.fill();
    }

    const dockH = 74;
    const y0 = H - dockH - (this.view.bottomSafe || 0);
    ctx.fillStyle = 'rgba(10, 10, 16, 0.86)';
    ctx.fillRect(0, y0, W, dockH + (this.view.bottomSafe || 0));
    ctx.fillStyle = 'rgba(239, 68, 68, 0.35)';
    ctx.fillRect(0, y0, W, 1);

    const px = 16 + ls;
    ctx.textAlign = 'left';
    ctx.fillStyle = '#86efac';
    ctx.font = 'bold 12px sans-serif';
    ctx.fillText('🛡️ 铁匠生命: ' + Math.max(0, Math.round(b.playerHp)) + ' / ' + b.playerMaxHp, px, y0 + 18);
    const pPct = Math.max(0, Math.min(1, b.playerHp / Math.max(1, b.playerMaxHp)));
    roundRect(ctx, px, y0 + 30, 190, 12, 6);
    ctx.fillStyle = 'rgba(20, 40, 30, 0.9)';
    ctx.fill();
    roundRect(ctx, px, y0 + 30, 190 * pPct, 12, 6);
    ctx.fillStyle = '#22c55e';
    ctx.fill();

    const swords = st.swords.slice(0, 4);
    const activeSw = this.engine.getBossSword();
    let sx = px + 210;
    for (let i = 0; i < swords.length; i++) {
      const s = swords[i];
      const isAct = activeSw && activeSw.id === s.id;
      roundRect(ctx, sx, y0 + 14, 82, 46, 8);
      ctx.fillStyle = isAct ? 'rgba(217, 119, 6, 0.45)' : 'rgba(30, 41, 59, 0.80)';
      ctx.fill();
      ctx.strokeStyle = isAct ? '#fbbf24' : 'rgba(148, 163, 184, 0.3)';
      ctx.stroke();
      ctx.textAlign = 'center';
      ctx.fillStyle = '#f8fafc';
      ctx.font = 'bold 12px sans-serif';
      ctx.fillText('+' + s.level, sx + 41, y0 + 28);
      ctx.fillStyle = '#fde047';
      ctx.font = '10px sans-serif';
      ctx.fillText(DATA.formatGold(this.engine.getSwordValue(s)) + 'G', sx + 41, y0 + 46);
      this.addHit('boss_select_sword', sx, y0 + 14, 82, 46, { swordId: s.id });
      sx += 88;
    }

    const rx = W - 16 - rs;
    const canUlt = !!(activeSw && activeSw.level >= 30 && (b.ultCooldown || 0) <= 0);
    const ultW = 148;
    const atkW = 152;

    roundRect(ctx, rx - ultW, y0 + 13, ultW, 48, 10);
    ctx.fillStyle = canUlt ? 'rgba(234, 179, 8, 0.96)' : 'rgba(51, 65, 85, 0.55)';
    ctx.fill();
    ctx.strokeStyle = canUlt ? '#fef08a' : 'rgba(148, 163, 184, 0.25)';
    ctx.stroke();
    ctx.textAlign = 'center';
    ctx.fillStyle = canUlt ? '#1e1b4b' : '#94a3b8';
    ctx.font = 'bold 12.5px sans-serif';
    ctx.fillText(canUlt ? '⚡ 弑龙圣斩 (+30)' : '⚡ 需+30解锁', rx - ultW / 2, y0 + 37);
    if (canUlt) this.addHit('boss_ultimate', rx - ultW, y0 + 13, ultW, 48);

    const atkX = rx - ultW - 10 - atkW;
    roundRect(ctx, atkX, y0 + 13, atkW, 48, 10);
    ctx.fillStyle = 'rgba(220, 38, 38, 0.92)';
    ctx.fill();
    ctx.strokeStyle = '#fca5a5';
    ctx.stroke();
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 13.5px sans-serif';
    ctx.fillText('⚔️ 挥剑斩龙', atkX + atkW / 2, y0 + 37);
    this.addHit('boss_attack', atkX, y0 + 13, atkW, 48);
  }

  _drawToast(ctx, W) {
    const raw = this.engine.toast;
    const text = typeof raw === 'string' ? raw : (raw && raw.text ? raw.text : '');
    if (!text) return;
    const color = (raw && raw.color) ? raw.color : '#fde68a';
    const ty = (this.view.topSafe || 0) + 86;
    ctx.font = 'bold 12px sans-serif';
    const tw = Math.min(W - 80, ctx.measureText(text).width + 28);
    const tx = (W - tw) / 2;
    roundRect(ctx, tx, ty, tw, 26, 13);
    ctx.fillStyle = 'rgba(15, 23, 42, 0.90)';
    ctx.fill();
    ctx.strokeStyle = color;
    ctx.lineWidth = 1.2;
    ctx.stroke();
    ctx.fillStyle = color;
    ctx.textAlign = 'center';
    ctx.fillText(text, W / 2, ty + 13);
  }

  _drawModalBackdrop(ctx, W, H) {
    ctx.fillStyle = 'rgba(5, 7, 12, 0.68)';
    ctx.fillRect(0, 0, W, H);
  }

  _drawStarterRelicModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const mw = Math.min(760, W - 48);
    const mh = 340;
    const mx = (W - mw) / 2;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(14, 18, 30, 0.94)';
    ctx.fill();
    ctx.strokeStyle = 'rgba(251, 191, 36, 0.65)';
    ctx.lineWidth = 1.8;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#fde68a';
    ctx.font = 'bold 19px sans-serif';
    ctx.fillText('⚔️ 巨龙契约启幕 · 免费挑选初始遗物（3 选 1）', W / 2, my + 32);
    ctx.fillStyle = '#94a3b8';
    ctx.font = '12px sans-serif';
    ctx.fillText('第 1 天免费赐福 · 第 2 天起可在右侧 3D 遗物售卖机投入实体剑（1 剑币）构筑流派', W / 2, my + 56);

    const choices = this.engine.state.starterRelicChoices || [];
    const gap = 16;
    const cw = (mw - 48 - gap * 2) / 3;
    const cy = my + 78;
    const ch = mh - 102;

    for (let i = 0; i < choices.length; i++) {
      const rid = choices[i];
      const def = DATA.RELIC_MAP[rid];
      if (!def) continue;
      const cx = mx + 24 + i * (cw + gap);
      const rarCol = def.rarity === 'legendary' ? '#f59e0b' : (def.rarity === 'rare' ? '#38bdf8' : '#cbd5e1');
      const rarLabel = def.rarity === 'legendary' ? '传说' : (def.rarity === 'rare' ? '稀有' : '普通');

      roundRect(ctx, cx, cy, cw, ch, 12);
      ctx.fillStyle = 'rgba(24, 30, 46, 0.94)';
      ctx.fill();
      ctx.strokeStyle = rarCol;
      ctx.lineWidth = 1.5;
      ctx.stroke();

      roundRect(ctx, cx + 14, cy + 14, 52, 22, 6);
      ctx.fillStyle = 'rgba(15, 23, 42, 0.85)';
      ctx.fill();
      ctx.fillStyle = rarCol;
      ctx.font = 'bold 11px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText(rarLabel, cx + 40, cy + 25);

      ctx.textAlign = 'left';
      ctx.fillStyle = '#f8fafc';
      ctx.font = 'bold 16px sans-serif';
      drawTextEllipsis(ctx, def.name, cx + 14, cy + 56, cw - 28);

      ctx.fillStyle = '#cbd5e1';
      ctx.font = '12.5px sans-serif';
      wrapText(ctx, def.desc, cx + 14, cy + 86, cw - 28, 20, 5);

      roundRect(ctx, cx + 14, cy + ch - 46, cw - 28, 34, 8);
      ctx.fillStyle = 'rgba(217, 119, 6, 0.92)';
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 13px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText('选择此遗物', cx + cw / 2, cy + ch - 29);

      this.addHit('pick_starter', cx, cy, cw, ch, { relicId: rid });
    }
  }

  _drawShatterRescueModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const p = this.engine.state.pendingShatter;
    const st = this.engine.state;
    const items = st.items || {};
    const mw = Math.min(540, W - 48);
    const mh = 290;
    const mx = (W - mw) / 2;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(24, 12, 18, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#ef4444';
    ctx.lineWidth = 1.8;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#fca5a5';
    ctx.font = 'bold 18px sans-serif';
    ctx.fillText('💥 剑胚崩碎危机！', W / 2, my + 32);
    ctx.fillStyle = '#e2e8f0';
    ctx.font = '13px sans-serif';
    ctx.fillText('+' + p.level + ' 剑胚（价值 ' + DATA.formatGold(p.value) + ' G）即将化为废铁', W / 2, my + 60);

    let by = my + 90;
    const btnW = mw - 64;
    const bx = mx + 32;

    if (items.dragon_scale > 0) {
      roundRect(ctx, bx, by, btnW, 38, 9);
      ctx.fillStyle = 'rgba(16, 185, 129, 0.9)';
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 13px sans-serif';
      ctx.fillText('🐉 消耗裂开的龙鳞保剑（余 ' + items.dragon_scale + '）', W / 2, by + 19);
      this.addHit('rescue_scale', bx, by, btnW, 38);
      by += 46;
    }
    if (items.regret_clock > 0) {
      roundRect(ctx, bx, by, btnW, 38, 9);
      ctx.fillStyle = 'rgba(124, 58, 237, 0.9)';
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 13px sans-serif';
      ctx.fillText('⏱ 消耗悔恨的发条回溯（余 ' + items.regret_clock + '）', W / 2, by + 19);
      this.addHit('rescue_clock', bx, by, btnW, 38);
      by += 46;
    }
    if (!st.adRescueUsedToday) {
      roundRect(ctx, bx, by, btnW, 38, 9);
      ctx.fillStyle = 'rgba(14, 165, 233, 0.92)';
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 13px sans-serif';
      ctx.fillText('📺 激励视频护剑挽回（每日 1 次）', W / 2, by + 19);
      this.addHit('rescue_ad', bx, by, btnW, 38);
      by += 46;
    }

    roundRect(ctx, bx, my + mh - 50, btnW, 36, 9);
    ctx.fillStyle = 'rgba(71, 85, 105, 0.85)';
    ctx.fill();
    ctx.fillStyle = '#e2e8f0';
    ctx.font = 'bold 12.5px sans-serif';
    ctx.fillText('接受碎剑（触发圣杯/断剑等碎剑遗物）', W / 2, my + mh - 32);
    this.addHit('confirm_shatter', bx, my + mh - 50, btnW, 36);
  }

  _drawSwordPayModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const modal = this.engine.swordPaymentModal;
    const def = DATA.RELIC_MAP[modal.relicId];
    const cost = modal.cost || 1;
    const picked = modal.selectedIds || [];
    const swords = this.engine.state.swords || [];
    const mw = Math.min(680, W - 48);
    const mh = 290;
    const mx = (W - mw) / 2;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(15, 20, 32, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#fbbf24';
    ctx.lineWidth = 1.6;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#fde68a';
    ctx.font = 'bold 17px sans-serif';
    ctx.fillText('⚔️ 投入实体剑兑换遗物：' + (def ? def.name : ''), W / 2, my + 30);
    ctx.fillStyle = '#94a3b8';
    ctx.font = '12px sans-serif';
    ctx.fillText('需投入 ' + cost + ' 把剑（已选 ' + picked.length + '/' + cost + '） · ' + (def ? def.desc : ''), W / 2, my + 54);

    const cols = Math.min(4, Math.max(1, swords.length));
    const gap = 10;
    const cw = Math.min(145, (mw - 48 - gap * (cols - 1)) / cols);
    for (let i = 0; i < Math.min(swords.length, 8); i++) {
      const sw = swords[i];
      const row = Math.floor(i / 4);
      const col = i % 4;
      const sx = mx + 24 + col * (cw + gap);
      const sy = my + 78 + row * 68;
      const isPicked = picked.indexOf(sw.id) !== -1;

      roundRect(ctx, sx, sy, cw, 58, 9);
      ctx.fillStyle = isPicked ? 'rgba(217, 119, 6, 0.48)' : 'rgba(30, 41, 59, 0.85)';
      ctx.fill();
      ctx.strokeStyle = isPicked ? '#fde047' : 'rgba(148, 163, 184, 0.32)';
      ctx.lineWidth = isPicked ? 1.8 : 1;
      ctx.stroke();

      ctx.textAlign = 'left';
      ctx.fillStyle = '#f8fafc';
      ctx.font = 'bold 13px sans-serif';
      ctx.fillText('+' + sw.level + ' 长剑', sx + 10, sy + 20);
      ctx.fillStyle = '#fde047';
      ctx.font = '11.5px sans-serif';
      ctx.fillText(DATA.formatGold(this.engine.getSwordValue(sw)) + ' G', sx + 10, sy + 42);
      this.addHit('toggle_pay_sword', sx, sy, cw, 58, { swordId: sw.id });
    }

    const ready = picked.length >= cost;
    const btnW = 180;
    roundRect(ctx, W / 2 - btnW - 12, my + mh - 54, btnW, 38, 9);
    ctx.fillStyle = 'rgba(71, 85, 105, 0.85)';
    ctx.fill();
    ctx.fillStyle = '#e2e8f0';
    ctx.font = 'bold 13px sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText('取消', W / 2 - btnW / 2 - 12, my + mh - 35);
    this.addHit('close_pay_modal', W / 2 - btnW - 12, my + mh - 54, btnW, 38);

    roundRect(ctx, W / 2 + 12, my + mh - 54, btnW, 38, 9);
    ctx.fillStyle = ready ? 'rgba(217, 119, 6, 0.94)' : 'rgba(51, 65, 85, 0.6)';
    ctx.fill();
    ctx.fillStyle = ready ? '#ffffff' : '#94a3b8';
    ctx.fillText('确认投入换取', W / 2 + btnW / 2 + 12, my + mh - 35);
    if (ready) this.addHit('confirm_pay_relic', W / 2 + 12, my + mh - 54, btnW, 38);
  }

  _drawRelicReplaceModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const modal = this.engine.relicReplaceModal;
    const newDef = DATA.RELIC_MAP[modal.relicId];
    const relics = this.engine.state.relics || [];
    const mw = Math.min(760, W - 48);
    const mh = 330;
    const mx = (W - mw) / 2;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(15, 20, 32, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#fbbf24';
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#fde68a';
    ctx.font = 'bold 17px sans-serif';
    ctx.fillText('🏺 8 槽遗物架已满 · 选择要替换的旧遗物', W / 2, my + 28);
    ctx.fillStyle = '#cbd5e1';
    ctx.font = '12px sans-serif';
    ctx.fillText('新遗物：' + (newDef ? newDef.name + ' — ' + newDef.desc : ''), W / 2, my + 52);

    const gap = 10;
    const cw = (mw - 48 - gap * 3) / 4;
    for (let i = 0; i < relics.length; i++) {
      const r = DATA.RELIC_MAP[relics[i]];
      if (!r) continue;
      const row = Math.floor(i / 4);
      const col = i % 4;
      const rx = mx + 24 + col * (cw + gap);
      const ry = my + 74 + row * 94;

      roundRect(ctx, rx, ry, cw, 84, 9);
      ctx.fillStyle = 'rgba(30, 41, 59, 0.9)';
      ctx.fill();
      ctx.strokeStyle = 'rgba(248, 113, 113, 0.55)';
      ctx.stroke();

      ctx.textAlign = 'left';
      ctx.fillStyle = '#f8fafc';
      ctx.font = 'bold 12.5px sans-serif';
      drawTextEllipsis(ctx, r.name, rx + 8, ry + 18, cw - 16);
      ctx.fillStyle = '#94a3b8';
      ctx.font = '10.5px sans-serif';
      wrapText(ctx, r.desc, rx + 8, ry + 36, cw - 16, 14, 3);
      this.addHit('confirm_replace_relic', rx, ry, cw, 84, { discardRelicId: r.id });
    }

    roundRect(ctx, W / 2 - 90, my + mh - 48, 180, 34, 8);
    ctx.fillStyle = 'rgba(71, 85, 105, 0.85)';
    ctx.fill();
    ctx.fillStyle = '#e2e8f0';
    ctx.font = 'bold 12.5px sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText('放弃新遗物', W / 2, my + mh - 31);
    this.addHit('close_replace_modal', W / 2 - 90, my + mh - 48, 180, 34);
  }

  _drawGhostMerchantModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const st = this.engine.state;
    const items = DATA.GHOST_ITEMS || [];
    const mw = Math.min(780, W - 48);
    const mh = 320;
    const mx = (W - mw) / 2;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(8, 22, 32, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#22d3ee';
    ctx.lineWidth = 1.6;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#67e8f9';
    ctx.font = 'bold 18px sans-serif';
    ctx.fillText('👻 幽灵商人黑市 · 仅收金币（当前 ' + DATA.formatGold(st.gold) + ' G）', W / 2, my + 30);

    const n = Math.max(1, items.length);
    const gap = 12;
    const cw = (mw - 48 - gap * (n - 1)) / n;
    const cy = my + 60;
    const ch = 188;

    for (let i = 0; i < items.length; i++) {
      const it = items[i];
      const cx = mx + 24 + i * (cw + gap);
      const left = (st.ghostMerchant && st.ghostMerchant.stock) ? (st.ghostMerchant.stock[it.id] || 0) : 0;
      const price = DATA.getGhostItemPrice(it, st.day);
      const canBuy = left > 0 && st.gold >= price;

      roundRect(ctx, cx, cy, cw, ch, 10);
      ctx.fillStyle = 'rgba(15, 34, 48, 0.92)';
      ctx.fill();
      ctx.strokeStyle = canBuy ? 'rgba(34, 211, 238, 0.65)' : 'rgba(71, 85, 105, 0.4)';
      ctx.stroke();

      ctx.textAlign = 'left';
      ctx.fillStyle = '#ecfeff';
      ctx.font = 'bold 13.5px sans-serif';
      drawTextEllipsis(ctx, it.name, cx + 10, cy + 22, cw - 20);

      ctx.fillStyle = '#94a3b8';
      ctx.font = '11.5px sans-serif';
      wrapText(ctx, it.desc, cx + 10, cy + 48, cw - 20, 17, 4);

      roundRect(ctx, cx + 10, cy + ch - 42, cw - 20, 32, 7);
      ctx.fillStyle = left <= 0 ? 'rgba(51, 65, 85, 0.5)' : (canBuy ? 'rgba(8, 145, 178, 0.92)' : 'rgba(51, 65, 85, 0.7)');
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 12px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText(left <= 0 ? '已售罄' : (DATA.formatGold(price) + ' G（余' + left + '）'), cx + cw / 2, cy + ch - 26);

      if (canBuy) this.addHit('buy_ghost', cx + 10, cy + ch - 42, cw - 20, 32, { itemId: it.id });
    }

    roundRect(ctx, W / 2 - 90, my + mh - 50, 180, 36, 9);
    ctx.fillStyle = 'rgba(51, 65, 85, 0.88)';
    ctx.fill();
    ctx.fillStyle = '#e2e8f0';
    ctx.font = 'bold 13px sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText('离开黑市', W / 2, my + mh - 32);
    this.addHit('close_merchant', W / 2 - 90, my + mh - 50, 180, 36);
  }

  _drawDayReportModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const r = this.engine.state.dayReport;
    const mw = Math.min(500, W - 48);
    const mh = 250;
    const mx = (W - mw) / 2;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(14, 18, 30, 0.96)';
    ctx.fill();
    ctx.strokeStyle = r.passed ? '#10b981' : '#ef4444';
    ctx.lineWidth = 1.8;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = r.passed ? '#6ee7b7' : '#fca5a5';
    ctx.font = 'bold 19px sans-serif';
    ctx.fillText(r.passed ? ('✅ 第 ' + r.day + ' 天纳贡达成！') : ('⚠️ 第 ' + r.day + ' 天贡额不足！'), W / 2, my + 38);

    ctx.fillStyle = '#e2e8f0';
    ctx.font = '13.5px sans-serif';
    ctx.fillText('上交贡台总值：' + DATA.formatGold(r.paid) + ' G / 目标 ' + DATA.formatGold(r.target) + ' G', W / 2, my + 82);
    ctx.fillStyle = '#fde047';
    ctx.fillText('结算折算金币：+' + DATA.formatGold(r.goldEarned) + ' G', W / 2, my + 112);
    if (!r.passed) {
      ctx.fillStyle = '#f87171';
      ctx.fillText('巨龙怒气 +1（当前 ' + this.engine.state.dragonRage + '/3，满 3 次工坊覆灭）', W / 2, my + 142);
    }

    roundRect(ctx, W / 2 - 110, my + mh - 62, 220, 42, 10);
    ctx.fillStyle = '#059669';
    ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText('继续下一天 →', W / 2, my + mh - 41);
    this.addHit('close_day_report', W / 2 - 110, my + mh - 62, 220, 42);
  }

  _drawBossResultModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const b = this.engine.state.boss;
    const win = !!b.victory;
    const mw = Math.min(500, W - 48);
    const mh = 250;
    const mx = (W - mw) / 2;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(18, 22, 34, 0.96)';
    ctx.fill();
    ctx.strokeStyle = win ? '#fbbf24' : '#ef4444';
    ctx.lineWidth = 2;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = win ? '#fde047' : '#fca5a5';
    ctx.font = 'bold 21px sans-serif';
    ctx.fillText(win ? '🏆 屠龙凯旋 · 契约终结！' : '💀 屠龙战败', W / 2, my + 44);
    ctx.fillStyle = '#e2e8f0';
    ctx.font = '13.5px sans-serif';
    ctx.fillText(win ? '你亲手锻造的神兵斩杀了贪婪古龙，工坊重获自由！' : '古龙吐息吞没了工坊，再试一次或重铸新局！', W / 2, my + 86);

    roundRect(ctx, W / 2 - 180, my + 136, 168, 42, 10);
    ctx.fillStyle = win ? '#d97706' : '#dc2626';
    ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 13.5px sans-serif';
    ctx.fillText(win ? '🔥 进入无尽模式' : '⚔️ 重试屠龙战', W / 2 - 96, my + 157);
    this.addHit(win ? 'continue_endless' : 'retry_boss', W / 2 - 180, my + 136, 168, 42);

    roundRect(ctx, W / 2 + 12, my + 136, 168, 42, 10);
    ctx.fillStyle = 'rgba(71, 85, 105, 0.9)';
    ctx.fill();
    ctx.fillStyle = '#e2e8f0';
    ctx.fillText('重铸新局', W / 2 + 96, my + 157);
    this.addHit('restart_run', W / 2 + 12, my + 136, 168, 42);
  }

  _drawGameOverModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const mw = Math.min(480, W - 48);
    const mh = 220;
    const mx = (W - mw) / 2;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(24, 10, 14, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#ef4444';
    ctx.lineWidth = 1.8;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#fca5a5';
    ctx.font = 'bold 20px sans-serif';
    ctx.fillText('🔥 巨龙震怒 · 工坊覆灭', W / 2, my + 48);
    ctx.fillStyle = '#e2e8f0';
    ctx.font = '13.5px sans-serif';
    ctx.fillText('累计 3 次未达贡额，契约终结于第 ' + this.engine.state.day + ' 天', W / 2, my + 92);

    roundRect(ctx, W / 2 - 110, my + 140, 220, 44, 10);
    ctx.fillStyle = '#dc2626';
    ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText('重铸新局', W / 2, my + 162);
    this.addHit('restart_run', W / 2 - 110, my + 140, 220, 44);
  }

  _drawSimulatedAdModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const ad = this.engine.simAd;
    const mw = 400;
    const mh = 180;
    const mx = (W - mw) / 2;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 14);
    ctx.fillStyle = 'rgba(15, 23, 42, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#38bdf8';
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#7dd3fc';
    ctx.font = 'bold 15px sans-serif';
    ctx.fillText('📺 激励视频预览模拟', W / 2, my + 36);
    ctx.fillStyle = '#e2e8f0';
    ctx.font = '13px sans-serif';
    ctx.fillText(ad.reason || '奖励发放中…', W / 2, my + 72);
    ctx.fillStyle = '#fde047';
    ctx.font = 'bold 18px sans-serif';
    ctx.fillText(Math.max(0, ad.timeLeft).toFixed(1) + 's', W / 2, my + 106);

    roundRect(ctx, W / 2 - 70, my + 132, 140, 32, 8);
    ctx.fillStyle = 'rgba(71, 85, 105, 0.85)';
    ctx.fill();
    ctx.fillStyle = '#cbd5e1';
    ctx.font = '12px sans-serif';
    ctx.fillText('放弃奖励', W / 2, my + 148);
    this.addHit('cancel_sim_ad', W / 2 - 70, my + 132, 140, 32);
  }
}

module.exports = { Hud2D };
