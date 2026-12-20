'use strict';

const DATA = require('./data');

function roundRect(ctx, x, y, w, h, r) {
  const rad = Math.min(r, w / 2, h / 2);
  ctx.beginPath();
  ctx.moveTo(x + rad, y);
  ctx.arcTo(x + w, y, x + w, y + h, rad);
  ctx.arcTo(x + w, y + h, x, y + h, rad);
  ctx.arcTo(x, y + h, x, y, rad);
  ctx.arcTo(x, y, x + w, y, rad);
  ctx.closePath();
}

function drawText(ctx, text, x, y, opts) {
  const o = opts || {};
  ctx.save();
  ctx.font = (o.bold ? 'bold ' : '') + (o.size || 13) + 'px -apple-system, BlinkMacSystemFont, "PingFang SC", "Microsoft YaHei", sans-serif';
  ctx.fillStyle = o.color || '#f3e4cc';
  ctx.textAlign = o.align || 'left';
  ctx.textBaseline = o.baseline || 'middle';
  if (o.maxWidth) {
    ctx.fillText(String(text), x, y, o.maxWidth);
  } else {
    ctx.fillText(String(text), x, y);
  }
  ctx.restore();
}

function drawWrappedText(ctx, text, x, y, maxW, lineH, opts) {
  const o = opts || {};
  ctx.save();
  ctx.font = (o.bold ? 'bold ' : '') + (o.size || 12) + 'px -apple-system, BlinkMacSystemFont, "PingFang SC", "Microsoft YaHei", sans-serif';
  ctx.fillStyle = o.color || '#d8c7b0';
  ctx.textAlign = o.align || 'left';
  ctx.textBaseline = 'top';
  const chars = String(text).split('');
  let line = '';
  let cy = y;
  const maxLines = o.maxLines || 3;
  let lineCount = 0;
  for (let i = 0; i < chars.length; i++) {
    const test = line + chars[i];
    if (ctx.measureText(test).width > maxW && line.length > 0) {
      lineCount++;
      if (lineCount >= maxLines) {
        ctx.fillText(line.slice(0, -1) + '…', x, cy);
        ctx.restore();
        return;
      }
      ctx.fillText(line, x, cy);
      line = chars[i];
      cy += lineH;
    } else {
      line = test;
    }
  }
  if (line) ctx.fillText(line, x, cy);
  ctx.restore();
}

class ForgeTaxRenderer {
  constructor(view, engine) {
    this.view = view;
    this.engine = engine;
    this.hitboxes = [];
    this.time = 0;
  }

  addHit(id, x, y, w, h, data) {
    this.hitboxes.push({ id, x, y, w, h, data });
  }

  hitTest(x, y) {
    for (let i = this.hitboxes.length - 1; i >= 0; i--) {
      const b = this.hitboxes[i];
      if (x >= b.x && x <= b.x + b.w && y >= b.y && y <= b.y + b.h) {
        return b;
      }
    }
    return null;
  }

  render(dt) {
    this.time += dt || 0.016;
    this.hitboxes = [];
    const { ctx, logicalW: W, logicalH: H, scaleX, scaleY, topSafe, bottomSafe } = this.view;
    const eng = this.engine;
    const st = eng.state;

    ctx.save();
    ctx.setTransform(scaleX, 0, 0, scaleY, 0, 0);

    // 震屏偏移
    if (eng.shakeTime > 0) {
      const sx = (Math.random() - 0.5) * 2 * eng.shakeMag;
      const sy = (Math.random() - 0.5) * 2 * eng.shakeMag;
      ctx.translate(sx, sy);
    }

    // 暗黑国风铁匠铺背景
    const bgGrad = ctx.createLinearGradient(0, 0, 0, H);
    bgGrad.addColorStop(0, '#1c120d');
    bgGrad.addColorStop(0.45, '#120b09');
    bgGrad.addColorStop(1, '#090605');
    ctx.fillStyle = bgGrad;
    ctx.fillRect(0, 0, W, H);

    // 屠龙终局战独占全屏视图
    if (st.boss.active) {
      this._renderDragonBoss(ctx, W, H, topSafe, bottomSafe);
      this._renderParticlesAndFloaters(ctx);
      this._renderFlashAndToast(ctx, W, topSafe);
      ctx.restore();
      return;
    }

    const hudBottom = this._renderTopHud(ctx, W, topSafe);
    const navTop = H - bottomSafe - 62;
    const contentTop = hudBottom + 8;
    const contentBottom = navTop - 8;

    if (eng.activeTab === 'forge') {
      this._renderForgeTab(ctx, W, contentTop, contentBottom);
    } else if (eng.activeTab === 'relics') {
      this._renderRelicsTab(ctx, W, contentTop, contentBottom);
    } else if (eng.activeTab === 'altar') {
      this._renderAltarTab(ctx, W, contentTop, contentBottom);
    } else if (eng.activeTab === 'merchant') {
      this._renderMerchantTab(ctx, W, contentTop, contentBottom);
    }

    this._renderBottomNav(ctx, W, navTop);
    this._renderParticlesAndFloaters(ctx);

    // 顶层模态框（按优先级渲染）
    if (eng.simAd) {
      this._renderSimAdModal(ctx, W, H);
    } else if (st.boss.victory) {
      this._renderBossVictoryModal(ctx, W, H);
    } else if (st.boss.defeat) {
      this._renderBossDefeatModal(ctx, W, H);
    } else if (st.gameOver) {
      this._renderGameOverModal(ctx, W, H);
    } else if (st.starterRelicChoices) {
      this._renderStarterRelicModal(ctx, W, H);
    } else if (st.pendingShatter) {
      this._renderShatterRescueModal(ctx, W, H);
    } else if (eng.relicReplaceModal) {
      this._renderRelicReplaceModal(ctx, W, H);
    } else if (eng.swordPaymentModal) {
      this._renderSwordPaymentModal(ctx, W, H);
    } else if (st.dayReport) {
      this._renderDayReportModal(ctx, W, H);
    }

    this._renderFlashAndToast(ctx, W, topSafe);
    ctx.restore();
  }

  _renderTopHud(ctx, W, topSafe) {
    const eng = this.engine;
    const st = eng.state;
    const sum = eng.getAltarSummary();
    const y0 = topSafe + 2;

    // 第一行：天数 | 巨龙怒气 | 金币 | 静音
    roundRect(ctx, 12, y0, 96, 30, 8);
    ctx.fillStyle = st.endlessMode ? '#3b1d4a' : '#2a1c14';
    ctx.fill();
    ctx.strokeStyle = 'rgba(212,154,69,0.45)';
    ctx.lineWidth = 1;
    ctx.stroke();
    const dayLabel = st.endlessMode ? ('无尽 第' + st.day + '天') : ('第 ' + st.day + '/24 天');
    drawText(ctx, dayLabel, 60, y0 + 15, { size: 12, bold: true, color: '#fde047', align: 'center' });

    // 巨龙怒气 0/3
    roundRect(ctx, 114, y0, 94, 30, 8);
    ctx.fillStyle = st.dragonRage >= 2 ? '#3d1313' : '#241712';
    ctx.fill();
    ctx.strokeStyle = st.dragonRage > 0 ? 'rgba(239,68,68,0.55)' : 'rgba(255,255,255,0.12)';
    ctx.stroke();
    drawText(ctx, '怒气', 124, y0 + 15, { size: 11, color: '#fca5a5' });
    for (let i = 0; i < 3; i++) {
      ctx.beginPath();
      ctx.arc(162 + i * 16, y0 + 15, 5, 0, Math.PI * 2);
      ctx.fillStyle = i < st.dragonRage ? '#ef4444' : '#3f2e26';
      ctx.fill();
    }

    // 金币
    roundRect(ctx, 214, y0, 126, 30, 8);
    ctx.fillStyle = '#241a10';
    ctx.fill();
    ctx.strokeStyle = 'rgba(250,204,21,0.4)';
    ctx.stroke();
    drawText(ctx, '💰 ' + DATA.formatGold(st.gold) + ' G', 277, y0 + 15, {
      size: 12, bold: true, color: '#facc15', align: 'center', maxWidth: 116
    });

    // 静音按钮
    roundRect(ctx, 346, y0, 32, 30, 8);
    ctx.fillStyle = '#261a14';
    ctx.fill();
    ctx.strokeStyle = 'rgba(255,255,255,0.15)';
    ctx.stroke();
    const muted = eng.sound && eng.sound.muted;
    drawText(ctx, muted ? '🔇' : '🔊', 362, y0 + 15, { size: 13, align: 'center' });
    this.addHit('toggle_mute', 346, y0, 32, 30);

    // 第二行：今日贡额进度条
    const y1 = y0 + 36;
    roundRect(ctx, 12, y1, W - 24, 32, 8);
    ctx.fillStyle = '#1b130f';
    ctx.fill();
    ctx.strokeStyle = sum.met ? 'rgba(52,211,153,0.6)' : 'rgba(212,154,69,0.35)';
    ctx.stroke();

    const pct = Math.min(1, sum.totalTribute / Math.max(1, sum.target));
    if (pct > 0) {
      roundRect(ctx, 13, y1 + 1, Math.max(10, (W - 26) * pct), 30, 7);
      ctx.fillStyle = sum.met ? 'rgba(16,185,129,0.28)' : 'rgba(217,119,6,0.28)';
      ctx.fill();
    }

    const chaliceText = sum.chalice > 0 ? (' (含圣杯' + DATA.formatGold(sum.chalice) + ')') : '';
    drawText(ctx, '今日贡额: ' + DATA.formatGold(sum.totalTribute) + ' / ' + DATA.formatGold(sum.target) + ' G' + chaliceText, 22, y1 + 16, {
      size: 11, bold: true, color: sum.met ? '#6ee7b7' : '#f3e4cc', maxWidth: 278
    });

    if (st.ghostMerchant.active) {
      roundRect(ctx, W - 88, y1 + 5, 70, 22, 6);
      ctx.fillStyle = '#0f3d33';
      ctx.fill();
      ctx.strokeStyle = '#34d399';
      ctx.stroke();
      drawText(ctx, '👻 商人来访', W - 53, y1 + 16, { size: 10, bold: true, color: '#6ee7b7', align: 'center' });
      this.addHit('tab_merchant', W - 88, y1 + 5, 70, 22);
    } else {
      drawText(ctx, sum.met ? '已达标 ✓' : '待交贡', W - 20, y1 + 16, {
        size: 11, bold: true, color: sum.met ? '#34d399' : '#fb923c', align: 'right'
      });
    }

    return y1 + 32;
  }

  _renderForgeTab(ctx, W, top, bottom) {
    const eng = this.engine;
    const st = eng.state;
    const sw = eng.getSelectedSword();
    const tickets = eng.getEffectiveTickets(sw);
    const inFrenzy = eng.isFrenzyActiveOn(sw);

    // 1. 铁砧上方实时明牌 5 态概率条
    const probItems = [
      { key: 'shatter',  label: '破坏', val: tickets.shatter,  color: tickets.shatter === 0 ? '#34d399' : '#ef4444' },
      { key: 'damage',   label: '损伤', val: tickets.damage,   color: '#fb923c' },
      { key: 'maintain', label: '维持', val: tickets.maintain, color: '#94a3b8' },
      { key: 'success',  label: '成功', val: tickets.success,  color: '#38bdf8' },
      { key: 'great',    label: '大成功', val: tickets.great,  color: '#fde047' }
    ];
    const cardW = 70;
    const gap = 4;
    const startX = Math.round((W - (cardW * 5 + gap * 4)) / 2);
    for (let i = 0; i < probItems.length; i++) {
      const p = probItems[i];
      const cx = startX + i * (cardW + gap);
      roundRect(ctx, cx, top, cardW, 50, 8);
      ctx.fillStyle = (p.key === 'shatter' && p.val === 0) ? 'rgba(16,185,129,0.16)' : '#1d1410';
      ctx.fill();
      ctx.strokeStyle = p.color;
      ctx.lineWidth = (p.key === 'shatter' && p.val === 0) ? 1.5 : 1;
      ctx.stroke();
      drawText(ctx, p.label, cx + cardW / 2, top + 15, { size: 11, color: '#d8c7b0', align: 'center' });
      drawText(ctx, DATA.formatPct(p.val), cx + cardW / 2, top + 34, { size: 13, bold: true, color: p.color, align: 'center' });
    }

    // 2. 铁砧与神剑展示台
    const stageY = top + 56;
    const stageH = 266;
    roundRect(ctx, 12, stageY, W - 24, stageH, 14);
    const stageGrad = ctx.createRadialGradient(W / 2, stageY + 125, 20, W / 2, stageY + 125, 195);
    if (inFrenzy) {
      stageGrad.addColorStop(0, 'rgba(250,204,21,0.34)');
      stageGrad.addColorStop(0.55, 'rgba(180,83,9,0.22)');
      stageGrad.addColorStop(1, '#18100c');
    } else if (sw && sw.preheatLeft > 0) {
      stageGrad.addColorStop(0, 'rgba(251,146,60,0.26)');
      stageGrad.addColorStop(0.6, 'rgba(124,45,18,0.14)');
      stageGrad.addColorStop(1, '#150e0b');
    } else {
      stageGrad.addColorStop(0, 'rgba(180,83,9,0.16)');
      stageGrad.addColorStop(1, '#140d0a');
    }
    ctx.fillStyle = stageGrad;
    ctx.fill();
    ctx.strokeStyle = inFrenzy ? '#facc15' : 'rgba(212,154,69,0.35)';
    ctx.lineWidth = inFrenzy ? 2 : 1;
    ctx.stroke();

    if (sw) {
      const tier = DATA.getSwordVisualTier(sw.level);
      const val = eng.getSwordValue(sw);

      // 剑名 + 等级 + 价值
      drawText(ctx, '+' + sw.level + ' ' + tier.title, 26, stageY + 22, { size: 17, bold: true, color: tier.color });
      drawText(ctx, '剑值 ' + DATA.formatGold(val) + ' G', W - 26, stageY + 22, { size: 15, bold: true, color: '#fde047', align: 'right' });

      // 状态标签行
      let badgeX = 26;
      const badgeY = stageY + 40;
      const drawBadge = (label, bg, fg) => {
        ctx.save();
        ctx.font = 'bold 10px -apple-system, sans-serif';
        const bw = ctx.measureText(label).width + 12;
        roundRect(ctx, badgeX, badgeY, bw, 18, 5);
        ctx.fillStyle = bg;
        ctx.fill();
        drawText(ctx, label, badgeX + bw / 2, badgeY + 9, { size: 10, bold: true, color: fg, align: 'center' });
        badgeX += bw + 6;
        ctx.restore();
      };
      if (inFrenzy) drawBadge('⚡ 入神狂敲 · 破坏 0%', 'rgba(250,204,21,0.28)', '#fde047');
      if (sw.preheatLeft > 0) drawBadge('🔥 预热免碎 ×' + sw.preheatLeft, 'rgba(251,146,60,0.28)', '#fdba74');
      if (sw.onAltar) drawBadge('贡台已置', 'rgba(52,211,153,0.25)', '#6ee7b7');
      if (eng.hasRelic('cracked_joint') && sw.damageStacks > 0) {
        drawBadge('接合片 -' + Math.min(60, sw.damageStacks * 15) + '%碎', 'rgba(249,115,22,0.25)', '#fb923c');
      }
      if (eng.hasRelic('giant_spine') && st.giantSpineShields > 0) {
        drawBadge('脊骨盾 ×' + st.giantSpineShields, 'rgba(56,189,248,0.25)', '#7dd3fc');
      }

      // 绘制铁砧 + 剑身 + 落锤动画
      this._drawAnvilAndSword(ctx, W / 2, stageY + 148, sw, tier, inFrenzy);

      // 底部：10 格入神充能条 OR 4 秒入神倒计时条
      const barX = 24;
      const barY = stageY + stageH - 44;
      const barW = W - 48;
      if (inFrenzy) {
        const ratio = Math.max(0, st.frenzy.timeLeft / Math.max(0.1, st.frenzy.duration));
        drawText(ctx, '⚡ 入神狂敲中！连点落锤无冷却 · 剩余 ' + st.frenzy.timeLeft.toFixed(1) + 's', W / 2, barY + 6, {
          size: 11, bold: true, color: '#fde047', align: 'center'
        });
        roundRect(ctx, barX, barY + 18, barW, 14, 7);
        ctx.fillStyle = '#2b1c0e';
        ctx.fill();
        roundRect(ctx, barX, barY + 18, Math.max(10, barW * ratio), 14, 7);
        const fGrad = ctx.createLinearGradient(barX, 0, barX + barW, 0);
        fGrad.addColorStop(0, '#f59e0b');
        fGrad.addColorStop(1, '#fef08a');
        ctx.fillStyle = fGrad;
        ctx.fill();
      } else {
        const req = eng.getFrenzyRequiredPips();
        const pips = sw.frenzyPips;
        drawText(ctx, '入神充能 ' + pips + '/' + req + (pips >= req ? '（下一锤触发 ' + eng.getFrenzyDuration().toFixed(1) + 's 入神！）' : '（满格下一锤 0% 碎裂）'), W / 2, barY + 6, {
          size: 11, bold: pips >= req, color: pips >= req ? '#fde047' : '#cbb79c', align: 'center'
        });
        const pipGap = 4;
        const pipW = (barW - pipGap * (req - 1)) / req;
        for (let i = 0; i < req; i++) {
          const px = barX + i * (pipW + pipGap);
          roundRect(ctx, px, barY + 19, pipW, 12, 4);
          ctx.fillStyle = i < pips ? (pips >= req ? '#fde047' : '#f59e0b') : '#2c2019';
          ctx.fill();
          ctx.strokeStyle = i < pips ? '#fef08a' : 'rgba(255,255,255,0.12)';
          ctx.lineWidth = 1;
          ctx.stroke();
        }
      }
    } else {
      drawText(ctx, '剑架已空，请前往「贡台」摇铃进入次日领取 3 把新剑', W / 2, stageY + stageH / 2, {
        size: 13, color: '#a8957e', align: 'center'
      });
    }

    // 3. 主操作区：落锤锻造 + 熔炉预热
    const actY = stageY + stageH + 8;
    const hammerW = 232;
    const preheatW = W - 24 - hammerW - 8;
    const canStrike = !!sw;
    const canPreheat = !!(sw && sw.strikes === 0 && !sw.preheated);

    // 落锤按钮
    roundRect(ctx, 12, actY, hammerW, 56, 12);
    const hGrad = ctx.createLinearGradient(12, actY, 12, actY + 56);
    if (!canStrike) {
      hGrad.addColorStop(0, '#3a2e28');
      hGrad.addColorStop(1, '#261e1a');
    } else if (inFrenzy) {
      hGrad.addColorStop(0, '#fde047');
      hGrad.addColorStop(1, '#d97706');
    } else {
      hGrad.addColorStop(0, '#d97706');
      hGrad.addColorStop(1, '#92400e');
    }
    ctx.fillStyle = hGrad;
    ctx.fill();
    ctx.strokeStyle = inFrenzy ? '#fef08a' : '#f59e0b';
    ctx.lineWidth = inFrenzy ? 2 : 1.2;
    ctx.stroke();
    drawText(ctx, inFrenzy ? '⚡ 狂敲！入神免碎' : '🔨 落锤锻造', 12 + hammerW / 2, actY + 23, {
      size: 17, bold: true, color: inFrenzy ? '#1c120d' : '#fff8eb', align: 'center'
    });
    drawText(ctx, inFrenzy ? '手速连点冲刺高价值' : '1000签五态实时抽签', 12 + hammerW / 2, actY + 42, {
      size: 10, color: inFrenzy ? '#451a03' : '#fde68a', align: 'center'
    });
    if (canStrike) this.addHit('strike', 12, actY, hammerW, 56);

    // 熔炉预热按钮
    const px = 12 + hammerW + 8;
    roundRect(ctx, px, actY, preheatW, 56, 12);
    ctx.fillStyle = canPreheat ? '#431407' : '#1e1612';
    ctx.fill();
    ctx.strokeStyle = canPreheat ? '#fb923c' : 'rgba(255,255,255,0.12)';
    ctx.lineWidth = 1.2;
    ctx.stroke();
    drawText(ctx, '🔥 熔炉预热', px + preheatW / 2, actY + 22, {
      size: 14, bold: true, color: canPreheat ? '#fdba74' : '#78695c', align: 'center'
    });
    const preSub = canPreheat
      ? ('前' + eng.getPreheatStrikes() + '锤免碎')
      : (sw && sw.preheatLeft > 0 ? ('免碎余 ' + sw.preheatLeft + ' 锤') : '仅未敲新剑');
    drawText(ctx, preSub, px + preheatW / 2, actY + 41, {
      size: 10, color: canPreheat ? '#fed7aa' : '#6b5d52', align: 'center'
    });
    if (canPreheat) this.addHit('preheat', px, actY, preheatW, 56);

    // 快捷工具条：上贡台 + 龙鳞/发条/星屑
    const utilY = actY + 62;
    const utilH = 34;
    // 上贡台/取回
    roundRect(ctx, 12, utilY, 108, utilH, 8);
    ctx.fillStyle = (sw && sw.onAltar) ? '#0f3d33' : '#251b15';
    ctx.fill();
    ctx.strokeStyle = (sw && sw.onAltar) ? '#34d399' : 'rgba(212,154,69,0.35)';
    ctx.stroke();
    drawText(ctx, (sw && sw.onAltar) ? '✓ 已置贡台' : '摆上贡台', 66, utilY + 17, {
      size: 11, bold: true, color: (sw && sw.onAltar) ? '#6ee7b7' : '#f3e4cc', align: 'center'
    });
    if (sw) this.addHit('toggle_altar_selected', 12, utilY, 108, utilH);

    // 龙鳞计数
    roundRect(ctx, 126, utilY, 74, utilH, 8);
    ctx.fillStyle = '#1b1512';
    ctx.fill();
    ctx.strokeStyle = 'rgba(52,211,153,0.3)';
    ctx.stroke();
    drawText(ctx, '🐉鳞×' + st.items.dragon_scale, 163, utilY + 17, { size: 11, color: '#6ee7b7', align: 'center' });

    // 悔恨发条（可点回溯）
    const canUndo = st.items.regret_clock > 0 && !!st.prevStrikeSnapshot;
    roundRect(ctx, 206, utilY, 82, utilH, 8);
    ctx.fillStyle = canUndo ? '#311b47' : '#1b1512';
    ctx.fill();
    ctx.strokeStyle = canUndo ? '#c084fc' : 'rgba(255,255,255,0.12)';
    ctx.stroke();
    drawText(ctx, '⏪发条×' + st.items.regret_clock, 247, utilY + 17, {
      size: 11, bold: canUndo, color: canUndo ? '#e9d5ff' : '#78695c', align: 'center'
    });
    if (canUndo) this.addHit('use_regret', 206, utilY, 82, utilH);

    // 冷却星屑（可点 +5 入神）
    const canDust = st.items.cool_stardust > 0 && sw && !inFrenzy;
    roundRect(ctx, 294, utilY, 84, utilH, 8);
    ctx.fillStyle = canDust ? '#122c44' : '#1b1512';
    ctx.fill();
    ctx.strokeStyle = canDust ? '#38bdf8' : 'rgba(255,255,255,0.12)';
    ctx.stroke();
    drawText(ctx, '✨星屑×' + st.items.cool_stardust, 336, utilY + 17, {
      size: 11, bold: canDust, color: canDust ? '#bae6fd' : '#78695c', align: 'center'
    });
    if (canDust) this.addHit('use_stardust', 294, utilY, 84, utilH);

    // 4. 剑架（Sword Rack）
    const rackY = utilY + utilH + 10;
    const rackH = Math.max(120, bottom - rackY);
    roundRect(ctx, 12, rackY, W - 24, rackH, 12);
    ctx.fillStyle = '#16100d';
    ctx.fill();
    ctx.strokeStyle = 'rgba(212,154,69,0.22)';
    ctx.stroke();

    drawText(ctx, '剑架 (' + st.swords.length + '把) · 未交贡/未换遗物的剑留至次日', 24, rackY + 16, {
      size: 11, bold: true, color: '#cbb79c'
    });

    const cols = 3;
    const cW = 110;
    const cH = Math.min(68, Math.floor((rackH - 36) / 2) - 4);
    const cGapX = 8;
    const cGapY = 6;
    const rackStartX = Math.round((W - (cols * cW + (cols - 1) * cGapX)) / 2);
    const visibleSwords = st.swords.slice(0, 6);
    for (let i = 0; i < visibleSwords.length; i++) {
      const s = visibleSwords[i];
      const col = i % cols;
      const row = Math.floor(i / cols);
      const sx = rackStartX + col * (cW + cGapX);
      const sy = rackY + 28 + row * (cH + cGapY);
      const isSel = sw && sw.id === s.id;
      const t = DATA.getSwordVisualTier(s.level);

      roundRect(ctx, sx, sy, cW, cH, 8);
      ctx.fillStyle = isSel ? '#2e1f14' : '#201712';
      ctx.fill();
      ctx.strokeStyle = isSel ? '#fde047' : (s.onAltar ? '#34d399' : 'rgba(255,255,255,0.12)');
      ctx.lineWidth = isSel ? 1.8 : 1;
      ctx.stroke();

      drawText(ctx, '+' + s.level, sx + 8, sy + 16, { size: 14, bold: true, color: t.color });
      if (s.preheatLeft > 0) {
        drawText(ctx, '🔥' + s.preheatLeft, sx + cW - 8, sy + 16, { size: 10, color: '#fdba74', align: 'right' });
      } else if (s.onAltar) {
        drawText(ctx, '贡台', sx + cW - 8, sy + 16, { size: 10, bold: true, color: '#34d399', align: 'right' });
      }
      drawText(ctx, DATA.formatGold(eng.getSwordValue(s)) + ' G', sx + 8, sy + 36, { size: 11, bold: true, color: '#facc15' });
      drawText(ctx, t.title, sx + 8, sy + cH - 12, { size: 10, color: '#a8957e', maxWidth: cW - 14 });
      this.addHit('select_sword', sx, sy, cW, cH, { swordId: s.id });
    }
    if (st.swords.length > 6) {
      drawText(ctx, '+另外 ' + (st.swords.length - 6) + ' 把见贡台', W - 22, rackY + 16, { size: 10, color: '#fb923c', align: 'right' });
    }
  }

  _drawAnvilAndSword(ctx, cx, cy, sword, tier, inFrenzy) {
    const eng = this.engine;
    ctx.save();

    // 铁砧底座
    ctx.fillStyle = '#2b2624';
    ctx.beginPath();
    ctx.moveTo(cx - 72, cy + 44);
    ctx.lineTo(cx + 72, cy + 44);
    ctx.lineTo(cx + 54, cy + 20);
    ctx.lineTo(cx - 54, cy + 20);
    ctx.closePath();
    ctx.fill();
    ctx.strokeStyle = '#574c47';
    ctx.lineWidth = 1.5;
    ctx.stroke();

    // 铁砧顶面
    roundRect(ctx, cx - 86, cy + 4, 172, 20, 6);
    ctx.fillStyle = '#3f3835';
    ctx.fill();
    ctx.strokeStyle = '#786b64';
    ctx.stroke();

    // 神剑光环
    const pulse = 0.6 + 0.4 * Math.sin(this.time * (inFrenzy ? 12 : 3.5));
    if (sword.level >= 3 || inFrenzy || sword.preheatLeft > 0) {
      ctx.save();
      ctx.shadowColor = inFrenzy ? '#fde047' : (sword.preheatLeft > 0 ? '#fb923c' : tier.glow);
      ctx.shadowBlur = inFrenzy ? 24 : (10 + Math.min(sword.level, 20) * 0.6) * pulse;
      ctx.strokeStyle = inFrenzy ? 'rgba(254,240,138,0.6)' : tier.color;
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.ellipse(cx, cy - 8, 96, 16, 0, 0, Math.PI * 2);
      ctx.stroke();
      ctx.restore();
    }

    // 水平横放于铁砧上的剑身
    const bounceY = eng.hammerAnim > 0.5 ? 2 : 0;
    const sy = cy - 6 + bounceY;

    // 剑柄
    roundRect(ctx, cx - 108, sy - 4, 34, 8, 3);
    ctx.fillStyle = '#78350f';
    ctx.fill();
    // 剑首
    ctx.beginPath();
    ctx.arc(cx - 110, sy, 6, 0, Math.PI * 2);
    ctx.fillStyle = '#d97706';
    ctx.fill();
    // 护手
    roundRect(ctx, cx - 76, sy - 16, 10, 32, 3);
    ctx.fillStyle = '#f59e0b';
    ctx.fill();

    // 剑刃
    const bladeGrad = ctx.createLinearGradient(cx - 66, sy - 10, cx + 106, sy + 10);
    bladeGrad.addColorStop(0, tier.bladeA);
    bladeGrad.addColorStop(0.55, tier.bladeB);
    bladeGrad.addColorStop(1, '#ffffff');
    ctx.fillStyle = bladeGrad;
    ctx.beginPath();
    ctx.moveTo(cx - 66, sy - 8);
    ctx.lineTo(cx + 82, sy - 6);
    ctx.lineTo(cx + 108, sy);
    ctx.lineTo(cx + 82, sy + 6);
    ctx.lineTo(cx - 66, sy + 8);
    ctx.closePath();
    ctx.fill();

    // 剑脊高光
    ctx.strokeStyle = 'rgba(255,255,255,0.65)';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.moveTo(cx - 62, sy);
    ctx.lineTo(cx + 96, sy);
    ctx.stroke();

    // 挥锤动画
    const angle = -0.75 + Math.sin(eng.hammerAnim * Math.PI) * 0.95;
    ctx.save();
    ctx.translate(cx + 52, cy - 52);
    ctx.rotate(angle);
    // 锤柄
    roundRect(ctx, -4, -6, 62, 8, 3);
    ctx.fillStyle = '#92400e';
    ctx.fill();
    // 锤头
    roundRect(ctx, -22, -20, 26, 36, 5);
    ctx.fillStyle = inFrenzy ? '#fde047' : '#64748b';
    ctx.fill();
    ctx.strokeStyle = '#e2e8f0';
    ctx.lineWidth = 1.2;
    ctx.stroke();
    ctx.restore();

    ctx.restore();
  }

  _renderRelicsTab(ctx, W, top, bottom) {
    const eng = this.engine;
    const st = eng.state;

    // 1. 8 槽遗物架
    const rackH = 186;
    roundRect(ctx, 12, top, W - 24, rackH, 12);
    ctx.fillStyle = '#18110e';
    ctx.fill();
    ctx.strokeStyle = 'rgba(212,154,69,0.32)';
    ctx.stroke();

    drawText(ctx, '遗物架 (' + st.relics.length + '/' + DATA.MAX_RELIC_SLOTS + ' 槽) · 点击遗物查看说明', 24, top + 18, {
      size: 12, bold: true, color: '#fde047'
    });

    const slotW = 84;
    const slotH = 60;
    const sGapX = 6;
    const sGapY = 6;
    const sStartX = Math.round((W - (slotW * 4 + sGapX * 3)) / 2);

    for (let i = 0; i < DATA.MAX_RELIC_SLOTS; i++) {
      const col = i % 4;
      const row = Math.floor(i / 4);
      const sx = sStartX + col * (slotW + sGapX);
      const sy = top + 32 + row * (slotH + sGapY);
      const rId = st.relics[i];
      const relic = rId ? DATA.RELIC_MAP[rId] : null;
      const isInspected = relic && eng.inspectedRelicId === relic.id;

      roundRect(ctx, sx, sy, slotW, slotH, 8);
      ctx.fillStyle = relic ? '#251a14' : '#130d0a';
      ctx.fill();
      const rar = relic ? DATA.RARITIES[relic.rarity] : null;
      ctx.strokeStyle = isInspected ? '#fde047' : (rar ? rar.color : 'rgba(255,255,255,0.08)');
      ctx.lineWidth = isInspected ? 1.8 : 1;
      ctx.stroke();

      if (relic) {
        drawText(ctx, relic.icon, sx + 14, sy + 20, { size: 15, bold: true, color: rar.color, align: 'center' });
        drawText(ctx, rar.label, sx + slotW - 6, sy + 14, { size: 9, color: rar.color, align: 'right' });
        drawText(ctx, relic.name, sx + slotW / 2, sy + 42, { size: 10, bold: true, color: '#f3e4cc', align: 'center', maxWidth: slotW - 8 });
        // 实时计数器
        let badge = '';
        if (relic.id === 'giant_spine') badge = '盾' + st.giantSpineShields + '/3';
        else if (relic.id === 'smith_will') badge = '余' + st.smithWillLeft;
        else if (relic.id === 'twin_seal') badge = st.twinCountToday + '/2';
        if (badge) {
          drawText(ctx, badge, sx + slotW - 6, sy + 26, { size: 9, color: '#fde047', align: 'right' });
        }
        this.addHit('inspect_relic', sx, sy, slotW, slotH, { relicId: relic.id });
      } else {
        drawText(ctx, '空槽', sx + slotW / 2, sy + slotH / 2, { size: 10, color: '#5c4d42', align: 'center' });
      }
    }

    // 底部详情提示栏
    const inspected = eng.inspectedRelicId ? DATA.RELIC_MAP[eng.inspectedRelicId] : null;
    const tipText = inspected
      ? (inspected.name + '：' + inspected.desc)
      : '提示：售卖机只收实体剑（1把剑=1剑币），金币仅用于刷新商店与幽灵商人。';
    drawText(ctx, tipText, 24, top + rackH - 14, { size: 10, color: inspected ? '#fde68a' : '#a8957e', maxWidth: W - 48 });

    // 2. 遗物售卖机（实体剑换遗物！）
    const shopY = top + rackH + 10;
    const shopH = bottom - shopY;
    roundRect(ctx, 12, shopY, W - 24, shopH, 12);
    ctx.fillStyle = '#18110e';
    ctx.fill();
    ctx.strokeStyle = 'rgba(212,154,69,0.32)';
    ctx.stroke();

    drawText(ctx, '遗物售卖机 · 仅收实体剑（剑架现有 ' + st.swords.length + ' 把）', 24, shopY + 18, {
      size: 12, bold: true, color: '#fb923c'
    });

    const cardH = Math.min(106, Math.floor((shopH - 96) / 3) - 6);
    for (let i = 0; i < st.shopRelics.length; i++) {
      const slot = st.shopRelics[i];
      const relic = DATA.RELIC_MAP[slot.id];
      if (!relic) continue;
      const arch = DATA.ARCHETYPES[relic.archetype];
      const rar = DATA.RARITIES[relic.rarity];
      const cy = shopY + 34 + i * (cardH + 8);

      roundRect(ctx, 22, cy, W - 44, cardH, 10);
      ctx.fillStyle = slot.bought ? '#130e0b' : '#241913';
      ctx.fill();
      ctx.strokeStyle = slot.bought ? 'rgba(255,255,255,0.08)' : rar.color;
      ctx.lineWidth = 1;
      ctx.stroke();

      // 图标框
      roundRect(ctx, 32, cy + 14, 42, 42, 8);
      ctx.fillStyle = '#140e0b';
      ctx.fill();
      ctx.strokeStyle = arch.color;
      ctx.stroke();
      drawText(ctx, relic.icon, 53, cy + 35, { size: 20, bold: true, color: rar.color, align: 'center' });

      // 名称 + 标签 + 说明
      drawText(ctx, relic.name, 84, cy + 20, { size: 14, bold: true, color: slot.bought ? '#6b5d52' : '#fff8eb' });
      drawText(ctx, '[' + rar.label + ' · ' + arch.name + ']', 84, cy + 38, { size: 10, color: arch.color });
      drawWrappedText(ctx, relic.desc, 84, cy + 50, W - 196, 15, { size: 11, color: '#cbb79c', maxLines: 2 });

      // 剑币购买按钮
      const bx = W - 106;
      const by = cy + Math.round((cardH - 42) / 2);
      const canAfford = !slot.bought && st.swords.length >= relic.costSwords;
      roundRect(ctx, bx, by, 76, 42, 8);
      ctx.fillStyle = slot.bought ? '#1f1916' : (canAfford ? '#92400e' : '#2c201b');
      ctx.fill();
      ctx.strokeStyle = slot.bought ? '#3f342d' : (canAfford ? '#fde047' : '#57463e');
      ctx.stroke();
      drawText(ctx, slot.bought ? '已售罄' : ('⚔️ ' + relic.costSwords + '剑币'), bx + 38, by + 16, {
        size: 12, bold: true, color: slot.bought ? '#6b5d52' : (canAfford ? '#fde047' : '#9c8a7a'), align: 'center'
      });
      if (!slot.bought) {
        drawText(ctx, '选剑支付', bx + 38, by + 31, { size: 9, color: canAfford ? '#fef08a' : '#78695c', align: 'center' });
        this.addHit('buy_relic_open', bx, by, 76, 42, { relicId: relic.id });
      }
    }

    // 刷新商店按钮（金币 + 每日1次可选激励视频）
    const btnY = shopY + shopH - 50;
    const rCost = eng.getRerollCost();
    const canReroll = st.gold >= rCost;
    roundRect(ctx, 22, btnY, 168, 40, 9);
    ctx.fillStyle = canReroll ? '#2f2213' : '#1b1410';
    ctx.fill();
    ctx.strokeStyle = canReroll ? '#facc15' : 'rgba(255,255,255,0.12)';
    ctx.stroke();
    drawText(ctx, '💰 刷新 (' + rCost + ' G)', 106, btnY + 20, {
      size: 12, bold: true, color: canReroll ? '#facc15' : '#6b5d52', align: 'center'
    });
    if (canReroll) this.addHit('reroll_gold', 22, btnY, 168, 40);

    const canAdReroll = !st.adRerollUsedToday;
    roundRect(ctx, 198, btnY, 170, 40, 9);
    ctx.fillStyle = canAdReroll ? '#1a2e22' : '#1b1410';
    ctx.fill();
    ctx.strokeStyle = canAdReroll ? '#34d399' : 'rgba(255,255,255,0.12)';
    ctx.stroke();
    drawText(ctx, canAdReroll ? '▶ 视频免费刷新(1/日)' : '今日免费刷新已用', 283, btnY + 20, {
      size: 11, bold: canAdReroll, color: canAdReroll ? '#6ee7b7' : '#6b5d52', align: 'center'
    });
    if (canAdReroll) this.addHit('reroll_ad', 198, btnY, 170, 40);
  }

  _renderAltarTab(ctx, W, top, bottom) {
    const eng = this.engine;
    const st = eng.state;
    const sum = eng.getAltarSummary();

    // 1. 巨龙契约纳贡概览
    const banH = 122;
    roundRect(ctx, 12, top, W - 24, banH, 12);
    ctx.fillStyle = '#1d130f';
    ctx.fill();
    ctx.strokeStyle = sum.met ? '#34d399' : '#d97706';
    ctx.stroke();

    drawText(ctx, '巨龙贡台 · 第 ' + st.day + (st.endlessMode ? ' 天 (无尽)' : '/24 天'), 24, top + 20, {
      size: 14, bold: true, color: '#fde047'
    });
    drawText(ctx, '巨龙怒气 ' + st.dragonRage + '/3', W - 24, top + 20, {
      size: 12, bold: true, color: st.dragonRage > 0 ? '#ef4444' : '#a8957e', align: 'right'
    });

    drawText(ctx, DATA.formatGold(sum.totalTribute) + ' / ' + DATA.formatGold(sum.target) + ' G', W / 2, top + 52, {
      size: 20, bold: true, color: sum.met ? '#34d399' : '#fb923c', align: 'center'
    });

    // 进度条
    roundRect(ctx, 24, top + 72, W - 48, 12, 6);
    ctx.fillStyle = '#2d1e17';
    ctx.fill();
    const pct = Math.min(1, sum.totalTribute / Math.max(1, sum.target));
    if (pct > 0) {
      roundRect(ctx, 24, top + 72, Math.max(10, (W - 48) * pct), 12, 6);
      ctx.fillStyle = sum.met ? '#10b981' : '#f59e0b';
      ctx.fill();
    }

    const note = sum.chalice > 0
      ? ('圣杯残值已计入 +' + DATA.formatGold(sum.chalice) + 'G · 摇铃后上交的剑转为金币')
      : '点击下方剑卡放上/取回贡台 · 上交的剑转为金币（金币不顶贡额）';
    drawText(ctx, note, W / 2, top + 102, { size: 10, color: '#cbb79c', align: 'center', maxWidth: W - 44 });

    // 2. 剑列表（点击放上/取回贡台）
    const listY = top + banH + 10;
    const bellH = 74;
    const listH = bottom - listY - bellH - 10;
    roundRect(ctx, 12, listY, W - 24, listH, 12);
    ctx.fillStyle = '#16100d';
    ctx.fill();
    ctx.strokeStyle = 'rgba(212,154,69,0.22)';
    ctx.stroke();

    drawText(ctx, '选择上交的剑（已上贡台 ' + sum.altarCount + ' 把 · 预计获金币 +' + DATA.formatGold(sum.goldReward) + ' G）', 24, listY + 18, {
      size: 11, bold: true, color: '#facc15'
    });

    if (st.swords.length === 0) {
      drawText(ctx, '当前没有实体剑，直接摇铃进入次日（将累计1次巨龙怒气）', W / 2, listY + listH / 2, {
        size: 12, color: '#a8957e', align: 'center'
      });
    } else {
      const cols = 2;
      const cW = 166;
      const cH = 66;
      const gx = 10;
      const gy = 8;
      const sx0 = Math.round((W - (cW * 2 + gx)) / 2);
      const maxShow = Math.min(st.swords.length, Math.floor((listH - 36) / (cH + gy)) * 2);
      for (let i = 0; i < maxShow; i++) {
        const s = st.swords[i];
        const col = i % cols;
        const row = Math.floor(i / cols);
        const cx = sx0 + col * (cW + gx);
        const cy = listY + 34 + row * (cH + gy);
        const t = DATA.getSwordVisualTier(s.level);

        roundRect(ctx, cx, cy, cW, cH, 9);
        ctx.fillStyle = s.onAltar ? '#0f2f27' : '#221813';
        ctx.fill();
        ctx.strokeStyle = s.onAltar ? '#34d399' : 'rgba(255,255,255,0.12)';
        ctx.lineWidth = s.onAltar ? 1.6 : 1;
        ctx.stroke();

        drawText(ctx, '+' + s.level + ' ' + t.title, cx + 10, cy + 20, { size: 13, bold: true, color: t.color, maxWidth: 108 });
        drawText(ctx, DATA.formatGold(eng.getSwordValue(s)) + ' G', cx + 10, cy + 44, { size: 12, bold: true, color: '#facc15' });
        drawText(ctx, s.onAltar ? '贡台 ✓' : '放上', cx + cW - 10, cy + 33, {
          size: 11, bold: true, color: s.onAltar ? '#6ee7b7' : '#a8957e', align: 'right'
        });
        this.addHit('toggle_altar', cx, cy, cW, cH, { swordId: s.id });
      }
    }

    // 3. 敲响贡铃按钮
    const bellY = bottom - bellH;
    roundRect(ctx, 12, bellY, W - 24, bellH, 14);
    const bGrad = ctx.createLinearGradient(12, bellY, 12, bellY + bellH);
    if (sum.met || sum.willSave) {
      bGrad.addColorStop(0, '#059669');
      bGrad.addColorStop(1, '#065f46');
    } else {
      bGrad.addColorStop(0, '#991b1b');
      bGrad.addColorStop(1, '#7f1d1d');
    }
    ctx.fillStyle = bGrad;
    ctx.fill();
    ctx.strokeStyle = (sum.met || sum.willSave) ? '#6ee7b7' : '#fca5a5';
    ctx.lineWidth = 1.5;
    ctx.stroke();

    const bellTitle = (st.day === 24 && !st.dragonDefeated && (sum.met || sum.willSave))
      ? '🔔 敲响终局贡铃 · 迎战贪婪巨龙！'
      : '🔔 敲响贡铃 · 结束今日';
    drawText(ctx, bellTitle, W / 2, bellY + 26, { size: 16, bold: true, color: '#ffffff', align: 'center' });

    let bellSub = '';
    if (sum.met) {
      bellSub = '纳贡达标！上交剑转化为 +' + DATA.formatGold(sum.goldReward) + ' G 金币';
    } else if (sum.willSave) {
      bellSub = '铁匠遗嘱生效：缺口 ≤15%，免除巨龙怒气！';
    } else {
      bellSub = '贡额尚缺 ' + DATA.formatGold(sum.shortfall) + ' G · 摇铃将使巨龙怒气 +1 (' + (st.dragonRage + 1) + '/3)';
    }
    drawText(ctx, bellSub, W / 2, bellY + 50, { size: 11, color: '#fde68a', align: 'center', maxWidth: W - 44 });
    this.addHit('ring_bell', 12, bellY, W - 24, bellH);
  }

  _renderMerchantTab(ctx, W, top, bottom) {
    const eng = this.engine;
    const st = eng.state;

    if (st.ghostMerchant.active) {
      roundRect(ctx, 12, top, W - 24, bottom - top, 12);
      ctx.fillStyle = '#111b19';
      ctx.fill();
      ctx.strokeStyle = 'rgba(52,211,153,0.45)';
      ctx.stroke();

      drawText(ctx, '👻 幽灵商人 · 第 ' + st.day + ' 天子时现身', 24, top + 22, { size: 15, bold: true, color: '#6ee7b7' });
      drawText(ctx, '仅收金币（持有 ' + DATA.formatGold(st.gold) + ' G）· 错过需再等 3 天', 24, top + 42, { size: 11, color: '#99f6e4' });

      const itemH = Math.min(98, Math.floor((bottom - top - 66) / DATA.GHOST_ITEMS.length) - 6);
      for (let i = 0; i < DATA.GHOST_ITEMS.length; i++) {
        const it = DATA.GHOST_ITEMS[i];
        const left = st.ghostMerchant.stock[it.id] || 0;
        const price = DATA.getGhostItemPrice(it, st.day);
        const canBuy = left > 0 && st.gold >= price;
        const cy = top + 58 + i * (itemH + 8);

        roundRect(ctx, 22, cy, W - 44, itemH, 10);
        ctx.fillStyle = '#162623';
        ctx.fill();
        ctx.strokeStyle = left > 0 ? 'rgba(52,211,153,0.35)' : 'rgba(255,255,255,0.08)';
        ctx.stroke();

        roundRect(ctx, 32, cy + 14, 42, 42, 8);
        ctx.fillStyle = '#0d1917';
        ctx.fill();
        ctx.strokeStyle = '#34d399';
        ctx.stroke();
        drawText(ctx, it.icon, 53, cy + 35, { size: 20, bold: true, color: '#6ee7b7', align: 'center' });

        drawText(ctx, it.name + '  (余' + left + ')', 84, cy + 22, { size: 13, bold: true, color: '#ecfdf5' });
        drawWrappedText(ctx, it.desc, 84, cy + 36, W - 196, 15, { size: 11, color: '#a7f3d0', maxLines: 2 });

        const bx = W - 108;
        const by = cy + Math.round((itemH - 40) / 2);
        roundRect(ctx, bx, by, 78, 40, 8);
        ctx.fillStyle = left <= 0 ? '#1b201f' : (canBuy ? '#047857' : '#242928');
        ctx.fill();
        ctx.strokeStyle = left <= 0 ? '#374151' : (canBuy ? '#6ee7b7' : '#4b5563');
        ctx.stroke();
        drawText(ctx, left <= 0 ? '售罄' : (DATA.formatGold(price) + ' G'), bx + 39, by + 20, {
          size: 12, bold: true, color: left <= 0 ? '#6b7280' : (canBuy ? '#fef08a' : '#9ca3af'), align: 'center'
        });
        if (canBuy) this.addHit('buy_ghost', bx, by, 78, 40, { itemId: it.id });
      }
      return;
    }

    // 非商人日：显示倒计时 + 消耗品库存 + 本局统计
    const nextGhost = st.day + (3 - (st.day % 3));
    const waitDays = nextGhost - st.day;

    roundRect(ctx, 12, top, W - 24, 150, 12);
    ctx.fillStyle = '#141a19';
    ctx.fill();
    ctx.strokeStyle = 'rgba(52,211,153,0.28)';
    ctx.stroke();
    drawText(ctx, '👻 幽灵商人尚未现身', W / 2, top + 36, { size: 16, bold: true, color: '#6ee7b7', align: 'center' });
    drawText(ctx, '距下次来访还有 ' + waitDays + ' 天（第 ' + nextGhost + ' 天出现）', W / 2, top + 66, { size: 13, color: '#d8c7b0', align: 'center' });
    drawText(ctx, '出售：裂开的龙鳞 · 悔恨的发条 · 冷却的星屑 · 额外剑胚', W / 2, top + 96, { size: 11, color: '#a8957e', align: 'center' });
    drawText(ctx, '当前持有：龙鳞×' + st.items.dragon_scale + '  发条×' + st.items.regret_clock + '  星屑×' + st.items.cool_stardust, W / 2, top + 124, {
      size: 12, bold: true, color: '#fde047', align: 'center'
    });

    // 本局统计卡
    const statY = top + 164;
    roundRect(ctx, 12, statY, W - 24, 210, 12);
    ctx.fillStyle = '#18110e';
    ctx.fill();
    ctx.strokeStyle = 'rgba(212,154,69,0.25)';
    ctx.stroke();
    drawText(ctx, '本局锻造档案', 24, statY + 24, { size: 14, bold: true, color: '#fde047' });
    const rows = [
      ['累计落锤次数', st.stats.totalStrikes + ' 锤'],
      ['大成功次数', st.stats.totalGreat + ' 次'],
      ['碎剑次数', st.stats.totalShatters + ' 把'],
      ['最高剑等级', '+' + st.stats.maxSwordLevel],
      ['最高单剑价值', DATA.formatGold(st.stats.maxSwordValue) + ' G'],
      ['已达标纳贡天数', st.stats.tributesMet + ' 天']
    ];
    for (let i = 0; i < rows.length; i++) {
      const ry = statY + 54 + i * 25;
      drawText(ctx, rows[i][0], 26, ry, { size: 12, color: '#cbb79c' });
      drawText(ctx, rows[i][1], W - 26, ry, { size: 12, bold: true, color: '#fff8eb', align: 'right' });
    }

    // 重开一局按钮
    const rY = statY + 226;
    roundRect(ctx, 12, rY, W - 24, 44, 10);
    ctx.fillStyle = '#2d1616';
    ctx.fill();
    ctx.strokeStyle = 'rgba(239,68,68,0.45)';
    ctx.stroke();
    drawText(ctx, '开启新轮回（重置本局）', W / 2, rY + 22, { size: 13, bold: true, color: '#fca5a5', align: 'center' });
    this.addHit('restart_run', 12, rY, W - 24, 44);
  }

  _renderBottomNav(ctx, W, navTop) {
    const eng = this.engine;
    const st = eng.state;
    const tabs = [
      { id: 'forge',    label: '打铁', icon: '🔨' },
      { id: 'relics',   label: '遗物', icon: '🏺' },
      { id: 'altar',    label: '贡台', icon: '🔔' },
      { id: 'merchant', label: '商贩', icon: '👻', dot: st.ghostMerchant.active }
    ];
    const tW = (W - 24) / 4;
    roundRect(ctx, 8, navTop, W - 16, 56, 14);
    ctx.fillStyle = '#19110d';
    ctx.fill();
    ctx.strokeStyle = 'rgba(212,154,69,0.28)';
    ctx.stroke();

    for (let i = 0; i < tabs.length; i++) {
      const t = tabs[i];
      const tx = 12 + i * tW;
      const active = eng.activeTab === t.id;
      if (active) {
        roundRect(ctx, tx + 4, navTop + 5, tW - 8, 46, 10);
        ctx.fillStyle = 'rgba(217,119,6,0.25)';
        ctx.fill();
        ctx.strokeStyle = '#f59e0b';
        ctx.stroke();
      }
      drawText(ctx, t.icon, tx + tW / 2, navTop + 21, { size: 17, align: 'center' });
      drawText(ctx, t.label, tx + tW / 2, navTop + 41, {
        size: 11, bold: active, color: active ? '#fde047' : '#a8957e', align: 'center'
      });
      if (t.dot) {
        ctx.beginPath();
        ctx.arc(tx + tW - 18, navTop + 14, 4.5, 0, Math.PI * 2);
        ctx.fillStyle = '#34d399';
        ctx.fill();
      }
      this.addHit('tab_' + t.id, tx, navTop, tW, 56);
    }
  }

  // 第 24 天屠龙终局战
  _renderDragonBoss(ctx, W, H, topSafe, bottomSafe) {
    const eng = this.engine;
    const st = eng.state;
    const b = st.boss;
    const sw = eng.getBossSword();
    const tier = sw ? DATA.getSwordVisualTier(sw.level) : DATA.getSwordVisualTier(0);
    const val = sw ? eng.getSwordValue(sw) : 0;
    const atk = DATA.getBossAttackPower(val);

    // 标题与倒计时
    drawText(ctx, '🐉 第 24 天终局 · 屠龙之战', W / 2, topSafe + 22, { size: 18, bold: true, color: '#fde047', align: 'center' });
    drawText(ctx, '剩余时间 ' + Math.ceil(b.timeLeft) + 's · 点击挥剑斩击巨龙！', W / 2, topSafe + 44, { size: 12, color: '#fca5a5', align: 'center' });

    // 巨龙血条 (4,000 HP)
    const hpY = topSafe + 62;
    roundRect(ctx, 20, hpY, W - 40, 22, 8);
    ctx.fillStyle = '#2d1111';
    ctx.fill();
    const hpPct = Math.max(0, b.hp / Math.max(1, b.maxHp));
    roundRect(ctx, 20, hpY, Math.max(8, (W - 40) * hpPct), 22, 8);
    ctx.fillStyle = '#ef4444';
    ctx.fill();
    ctx.strokeStyle = '#fca5a5';
    ctx.stroke();
    drawText(ctx, '贪婪巨龙 HP: ' + b.hp + ' / ' + b.maxHp, W / 2, hpY + 11, { size: 12, bold: true, color: '#ffffff', align: 'center' });

    // 巨龙视觉舞台
    const arenaY = hpY + 34;
    const arenaH = 270;
    roundRect(ctx, 16, arenaY, W - 32, arenaH, 16);
    const aGrad = ctx.createRadialGradient(W / 2, arenaY + 125, 20, W / 2, arenaY + 125, 190);
    aGrad.addColorStop(0, eng.bossHitFlash > 0 ? 'rgba(254,240,138,0.45)' : 'rgba(185,28,28,0.34)');
    aGrad.addColorStop(1, '#120808');
    ctx.fillStyle = aGrad;
    ctx.fill();
    ctx.strokeStyle = '#dc2626';
    ctx.stroke();

    // 简化威严巨龙剪影
    const dx = W / 2;
    const dy = arenaY + 130 + Math.sin(this.time * 3) * 6;
    ctx.save();
    // 龙翼
    ctx.fillStyle = eng.bossHitFlash > 0 ? '#fef08a' : '#7f1d1d';
    ctx.beginPath();
    ctx.moveTo(dx, dy);
    ctx.lineTo(dx - 135, dy - 70);
    ctx.lineTo(dx - 95, dy + 28);
    ctx.closePath();
    ctx.fill();
    ctx.beginPath();
    ctx.moveTo(dx, dy);
    ctx.lineTo(dx + 135, dy - 70);
    ctx.lineTo(dx + 95, dy + 28);
    ctx.closePath();
    ctx.fill();
    // 龙头
    ctx.fillStyle = eng.bossHitFlash > 0 ? '#fde047' : '#991b1b';
    ctx.beginPath();
    ctx.moveTo(dx, dy - 56);
    ctx.lineTo(dx + 46, dy - 10);
    ctx.lineTo(dx + 28, dy + 48);
    ctx.lineTo(dx, dy + 64);
    ctx.lineTo(dx - 28, dy + 48);
    ctx.lineTo(dx - 46, dy - 10);
    ctx.closePath();
    ctx.fill();
    ctx.strokeStyle = '#f59e0b';
    ctx.lineWidth = 2;
    ctx.stroke();
    // 龙角
    ctx.strokeStyle = '#fde047';
    ctx.lineWidth = 4;
    ctx.beginPath();
    ctx.moveTo(dx - 26, dy - 38);
    ctx.lineTo(dx - 52, dy - 84);
    ctx.moveTo(dx + 26, dy - 38);
    ctx.lineTo(dx + 52, dy - 84);
    ctx.stroke();
    // 龙眼
    ctx.fillStyle = '#fef08a';
    ctx.beginPath();
    ctx.arc(dx - 16, dy - 6, 6, 0, Math.PI * 2);
    ctx.arc(dx + 16, dy - 6, 6, 0, Math.PI * 2);
    ctx.fill();
    // 斩击剑光
    if (eng.bossSlashAnim > 0) {
      ctx.strokeStyle = 'rgba(254,240,138,' + eng.bossSlashAnim + ')';
      ctx.lineWidth = 6;
      ctx.beginPath();
      ctx.moveTo(dx - 90, dy + 60);
      ctx.lineTo(dx + 90, dy - 60);
      ctx.stroke();
    }
    ctx.restore();
    this.addHit('boss_attack', 16, arenaY, W - 32, arenaH);

    // 玩家血条 (1,000 HP)
    const pHpY = arenaY + arenaH + 12;
    roundRect(ctx, 20, pHpY, W - 40, 20, 7);
    ctx.fillStyle = '#14291e';
    ctx.fill();
    const pPct = Math.max(0, b.playerHp / Math.max(1, b.playerMaxHp));
    roundRect(ctx, 20, pHpY, Math.max(8, (W - 40) * pPct), 20, 7);
    ctx.fillStyle = '#10b981';
    ctx.fill();
    ctx.strokeStyle = '#6ee7b7';
    ctx.stroke();
    const shText = b.shield > 0 ? (' (+护盾' + b.shield + ')') : '';
    drawText(ctx, '铁匠 HP: ' + b.playerHp + ' / ' + b.playerMaxHp + shText, W / 2, pHpY + 10, {
      size: 11, bold: true, color: '#ffffff', align: 'center'
    });

    // 当前出战神剑信息
    const infoY = pHpY + 30;
    roundRect(ctx, 16, infoY, W - 32, 62, 10);
    ctx.fillStyle = '#1d1410';
    ctx.fill();
    ctx.strokeStyle = tier.color;
    ctx.stroke();
    if (sw) {
      drawText(ctx, '出战神剑：+' + sw.level + ' ' + tier.title, 28, infoY + 20, { size: 14, bold: true, color: tier.color });
      drawText(ctx, '剑值 ' + DATA.formatGold(val) + ' G · 单击伤害 ' + atk + ' · 终极技 ' + (atk * 3), 28, infoY + 42, { size: 11, color: '#fde68a' });
    }

    // 切换神剑（如有多把留存）
    const swRowY = infoY + 70;
    const bossSwords = st.swords.slice(0, 3);
    for (let i = 0; i < bossSwords.length; i++) {
      const s = bossSwords[i];
      const bx = 16 + i * 122;
      const sel = sw && sw.id === s.id;
      roundRect(ctx, bx, swRowY, 114, 34, 8);
      ctx.fillStyle = sel ? '#342214' : '#1b1410';
      ctx.fill();
      ctx.strokeStyle = sel ? '#fde047' : 'rgba(255,255,255,0.12)';
      ctx.stroke();
      drawText(ctx, '+' + s.level + ' (' + DATA.getBossAttackPower(eng.getSwordValue(s)) + '伤)', bx + 57, swRowY + 17, {
        size: 11, bold: sel, color: sel ? '#fde047' : '#cbb79c', align: 'center'
      });
      this.addHit('boss_select_sword', bx, swRowY, 114, 34, { swordId: s.id });
    }

    // 底部战斗按钮：普通挥剑 + (+30) 弑龙圣斩
    const btnY = H - bottomSafe - 140;
    roundRect(ctx, 16, btnY, W - 32, 60, 12);
    const atkGrad = ctx.createLinearGradient(16, btnY, 16, btnY + 60);
    atkGrad.addColorStop(0, '#dc2626');
    atkGrad.addColorStop(1, '#991b1b');
    ctx.fillStyle = atkGrad;
    ctx.fill();
    ctx.strokeStyle = '#fca5a5';
    ctx.stroke();
    drawText(ctx, '⚔️ 挥剑斩龙 (-' + atk + ' HP)', W / 2, btnY + 30, { size: 17, bold: true, color: '#ffffff', align: 'center' });
    this.addHit('boss_attack', 16, btnY, W - 32, 60);

    const ultY = btnY + 68;
    const hasUlt = sw && sw.level >= 30;
    const ultReady = hasUlt && b.ultCooldown <= 0;
    roundRect(ctx, 16, ultY, W - 32, 54, 12);
    ctx.fillStyle = ultReady ? '#ca8a04' : '#241b16';
    ctx.fill();
    ctx.strokeStyle = ultReady ? '#fef08a' : 'rgba(255,255,255,0.14)';
    ctx.lineWidth = ultReady ? 2 : 1;
    ctx.stroke();
    const ultLabel = !hasUlt
      ? '🔒 终极形态「弑龙圣斩」（需 +30 神剑解锁）'
      : (ultReady ? '🌟 释放终极技「弑龙圣斩」(-' + (atk * 3) + ' HP)' : '弑龙圣斩冷却中 (' + b.ultCooldown.toFixed(1) + 's)');
    drawText(ctx, ultLabel, W / 2, ultY + 27, {
      size: 13, bold: ultReady, color: ultReady ? '#1c120d' : '#8c7a6b', align: 'center'
    });
    if (ultReady) this.addHit('boss_ultimate', 16, ultY, W - 32, 54);
  }

  // ===== 模态弹窗 =====

  _drawModalBackdrop(ctx, W, H) {
    ctx.fillStyle = 'rgba(0,0,0,0.78)';
    ctx.fillRect(0, 0, W, H);
  }

  _renderStarterRelicModal(ctx, W, H) {
    const st = this.engine.state;
    this._drawModalBackdrop(ctx, W, H);
    const mx = 16;
    const my = 110;
    const mw = W - 32;
    const mh = 540;
    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = '#1b120e';
    ctx.fill();
    ctx.strokeStyle = '#d97706';
    ctx.lineWidth = 2;
    ctx.stroke();

    drawText(ctx, '第 1 天 · 免费三选一初始遗物', W / 2, my + 34, { size: 18, bold: true, color: '#fde047', align: 'center' });
    drawText(ctx, '挑选你的开局流派核心，之后遗物需用实体剑换取', W / 2, my + 58, { size: 11, color: '#cbb79c', align: 'center' });

    const choices = st.starterRelicChoices || [];
    for (let i = 0; i < choices.length; i++) {
      const relic = DATA.RELIC_MAP[choices[i]];
      if (!relic) continue;
      const arch = DATA.ARCHETYPES[relic.archetype];
      const rar = DATA.RARITIES[relic.rarity];
      const cy = my + 84 + i * 142;

      roundRect(ctx, mx + 16, cy, mw - 32, 128, 12);
      ctx.fillStyle = '#261a14';
      ctx.fill();
      ctx.strokeStyle = rar.color;
      ctx.lineWidth = 1.4;
      ctx.stroke();

      roundRect(ctx, mx + 28, cy + 18, 48, 48, 10);
      ctx.fillStyle = '#140e0b';
      ctx.fill();
      ctx.strokeStyle = arch.color;
      ctx.stroke();
      drawText(ctx, relic.icon, mx + 52, cy + 42, { size: 22, bold: true, color: rar.color, align: 'center' });

      drawText(ctx, relic.name, mx + 88, cy + 26, { size: 15, bold: true, color: '#fff8eb' });
      drawText(ctx, rar.label + ' · ' + arch.name, mx + 88, cy + 46, { size: 11, color: arch.color });
      drawWrappedText(ctx, relic.desc, mx + 28, cy + 74, mw - 56, 17, { size: 12, color: '#e7d5bc', maxLines: 2 });

      roundRect(ctx, mx + mw - 102, cy + 20, 72, 32, 8);
      ctx.fillStyle = '#b45309';
      ctx.fill();
      drawText(ctx, '选择', mx + mw - 66, cy + 36, { size: 12, bold: true, color: '#fde047', align: 'center' });
      this.addHit('pick_starter', mx + 16, cy, mw - 32, 128, { relicId: relic.id });
    }
  }

  _renderSwordPaymentModal(ctx, W, H) {
    const eng = this.engine;
    const st = eng.state;
    const modal = eng.swordPaymentModal;
    const relic = DATA.RELIC_MAP[modal.relicId];
    this._drawModalBackdrop(ctx, W, H);

    const mx = 16;
    const my = 120;
    const mw = W - 32;
    const mh = 540;
    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = '#1b120e';
    ctx.fill();
    ctx.strokeStyle = '#f59e0b';
    ctx.lineWidth = 2;
    ctx.stroke();

    drawText(ctx, '实体剑支付（剑币）', W / 2, my + 30, { size: 17, bold: true, color: '#fde047', align: 'center' });
    drawText(ctx, '购买「' + relic.name + '」需投入 ' + modal.needed + ' 把实体剑（已选 ' + modal.selectedIds.length + '/' + modal.needed + '）', W / 2, my + 54, {
      size: 11, color: '#cbb79c', align: 'center'
    });

    const cols = 2;
    const cW = 158;
    const cH = 62;
    const sx0 = mx + 16;
    const list = st.swords.slice(0, 10);
    for (let i = 0; i < list.length; i++) {
      const s = list[i];
      const col = i % cols;
      const row = Math.floor(i / cols);
      const cx = sx0 + col * (cW + 10);
      const cy = my + 78 + row * (cH + 8);
      const sel = modal.selectedIds.indexOf(s.id) !== -1;
      const t = DATA.getSwordVisualTier(s.level);

      roundRect(ctx, cx, cy, cW, cH, 9);
      ctx.fillStyle = sel ? '#3d1e12' : '#241914';
      ctx.fill();
      ctx.strokeStyle = sel ? '#fde047' : 'rgba(255,255,255,0.12)';
      ctx.lineWidth = sel ? 1.8 : 1;
      ctx.stroke();
      drawText(ctx, '+' + s.level + ' ' + t.title, cx + 10, cy + 20, { size: 12, bold: true, color: t.color });
      drawText(ctx, DATA.formatGold(eng.getSwordValue(s)) + ' G', cx + 10, cy + 42, { size: 11, color: '#facc15' });
      drawText(ctx, sel ? '✓ 已选' : '选择', cx + cW - 10, cy + 31, { size: 11, bold: sel, color: sel ? '#fde047' : '#a8957e', align: 'right' });
      this.addHit('toggle_pay_sword', cx, cy, cW, cH, { swordId: s.id });
    }

    const ready = modal.selectedIds.length === modal.needed;
    const btnY = my + mh - 60;
    roundRect(ctx, mx + 16, btnY, 150, 44, 10);
    ctx.fillStyle = '#2c221d';
    ctx.fill();
    drawText(ctx, '取消', mx + 91, btnY + 22, { size: 13, color: '#d8c7b0', align: 'center' });
    this.addHit('close_pay_modal', mx + 16, btnY, 150, 44);

    roundRect(ctx, mx + mw - 186, btnY, 170, 44, 10);
    ctx.fillStyle = ready ? '#b45309' : '#2c201b';
    ctx.fill();
    ctx.strokeStyle = ready ? '#fde047' : '#57463e';
    ctx.stroke();
    drawText(ctx, '确认投入换取遗物', mx + mw - 101, btnY + 22, {
      size: 13, bold: true, color: ready ? '#fde047' : '#78695c', align: 'center'
    });
    if (ready) this.addHit('confirm_pay_relic', mx + mw - 186, btnY, 170, 44);
  }

  _renderRelicReplaceModal(ctx, W, H) {
    const eng = this.engine;
    const st = eng.state;
    const modal = eng.relicReplaceModal;
    const newRelic = DATA.RELIC_MAP[modal.relicId];
    this._drawModalBackdrop(ctx, W, H);

    const mx = 16;
    const my = 120;
    const mw = W - 32;
    const mh = 520;
    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = '#1b120e';
    ctx.fill();
    ctx.strokeStyle = '#ef4444';
    ctx.lineWidth = 2;
    ctx.stroke();

    drawText(ctx, '遗物架已满 (8/8) · 弃旧换新', W / 2, my + 30, { size: 16, bold: true, color: '#fca5a5', align: 'center' });
    drawText(ctx, '选择弃置 1 件旧遗物以装备「' + newRelic.name + '」', W / 2, my + 54, { size: 11, color: '#cbb79c', align: 'center' });

    for (let i = 0; i < st.relics.length; i++) {
      const r = DATA.RELIC_MAP[st.relics[i]];
      if (!r) continue;
      const col = i % 2;
      const row = Math.floor(i / 2);
      const cx = mx + 16 + col * 168;
      const cy = my + 78 + row * 86;
      roundRect(ctx, cx, cy, 158, 76, 9);
      ctx.fillStyle = '#261a14';
      ctx.fill();
      ctx.strokeStyle = 'rgba(239,68,68,0.45)';
      ctx.stroke();
      drawText(ctx, r.name, cx + 10, cy + 20, { size: 12, bold: true, color: '#fff8eb' });
      drawWrappedText(ctx, r.shortDesc, cx + 10, cy + 34, 138, 14, { size: 10, color: '#cbb79c', maxLines: 2 });
      this.addHit('confirm_replace_relic', cx, cy, 158, 76, { discardRelicId: r.id });
    }

    roundRect(ctx, mx + 16, my + mh - 56, mw - 32, 42, 10);
    ctx.fillStyle = '#2c221d';
    ctx.fill();
    drawText(ctx, '取消购买', W / 2, my + mh - 35, { size: 13, color: '#d8c7b0', align: 'center' });
    this.addHit('close_replace_modal', mx + 16, my + mh - 56, mw - 32, 42);
  }

  _renderShatterRescueModal(ctx, W, H) {
    const st = this.engine.state;
    const ps = st.pendingShatter;
    this._drawModalBackdrop(ctx, W, H);

    const mx = 22;
    const my = 180;
    const mw = W - 44;
    const mh = 390;
    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = '#201110';
    ctx.fill();
    ctx.strokeStyle = '#ef4444';
    ctx.lineWidth = 2;
    ctx.stroke();

    drawText(ctx, '💥 剑身崩裂！', W / 2, my + 34, { size: 20, bold: true, color: '#fca5a5', align: 'center' });
    drawText(ctx, '+' + ps.level + ' 剑（峰值 ' + DATA.formatGold(ps.peakValue) + ' G）即将碎裂归零', W / 2, my + 62, {
      size: 12, color: '#f3e4cc', align: 'center'
    });

    let by = my + 94;
    const btnH = 54;

    // 1. 裂开的龙鳞
    const hasScale = st.items.dragon_scale > 0;
    roundRect(ctx, mx + 18, by, mw - 36, btnH, 10);
    ctx.fillStyle = hasScale ? '#065f46' : '#241b19';
    ctx.fill();
    ctx.strokeStyle = hasScale ? '#34d399' : '#4b3f3c';
    ctx.stroke();
    drawText(ctx, '🐉 使用「裂开的龙鳞」护剑（余 ' + st.items.dragon_scale + '）', W / 2, by + 27, {
      size: 13, bold: true, color: hasScale ? '#ecfdf5' : '#78695c', align: 'center'
    });
    if (hasScale) this.addHit('rescue_scale', mx + 18, by, mw - 36, btnH);
    by += btnH + 12;

    // 2. 悔恨的发条
    const hasClock = st.items.regret_clock > 0;
    roundRect(ctx, mx + 18, by, mw - 36, btnH, 10);
    ctx.fillStyle = hasClock ? '#4c1d95' : '#241b19';
    ctx.fill();
    ctx.strokeStyle = hasClock ? '#c084fc' : '#4b3f3c';
    ctx.stroke();
    drawText(ctx, '⏪ 使用「悔恨的发条」回溯（余 ' + st.items.regret_clock + '）', W / 2, by + 27, {
      size: 13, bold: true, color: hasClock ? '#f3e8ff' : '#78695c', align: 'center'
    });
    if (hasClock) this.addHit('rescue_clock', mx + 18, by, mw - 36, btnH);
    by += btnH + 12;

    // 3. 可选 1/日 IAA 激励视频
    const canAd = !st.adRescueUsedToday;
    roundRect(ctx, mx + 18, by, mw - 36, btnH, 10);
    ctx.fillStyle = canAd ? '#92400e' : '#241b19';
    ctx.fill();
    ctx.strokeStyle = canAd ? '#fde047' : '#4b3f3c';
    ctx.stroke();
    drawText(ctx, canAd ? '▶ 看激励视频召唤应急龙鳞（每日1次）' : '今日激励视频护剑已用完', W / 2, by + 27, {
      size: 13, bold: true, color: canAd ? '#fde047' : '#78695c', align: 'center'
    });
    if (canAd) this.addHit('rescue_ad', mx + 18, by, mw - 36, btnH);
    by += btnH + 16;

    // 4. 接受碎剑
    roundRect(ctx, mx + 18, by, mw - 36, 44, 10);
    ctx.fillStyle = '#2d1c1b';
    ctx.fill();
    ctx.strokeStyle = 'rgba(255,255,255,0.18)';
    ctx.stroke();
    drawText(ctx, '接受碎剑（触发兜底遗物）', W / 2, by + 22, { size: 12, color: '#d8c7b0', align: 'center' });
    this.addHit('confirm_shatter', mx + 18, by, mw - 36, 44);
  }

  _renderDayReportModal(ctx, W, H) {
    const rep = this.engine.state.dayReport;
    this._drawModalBackdrop(ctx, W, H);
    const mx = 28;
    const my = 240;
    const mw = W - 56;
    const mh = 290;
    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = '#1b120e';
    ctx.fill();
    ctx.strokeStyle = rep.passed ? '#34d399' : '#ef4444';
    ctx.lineWidth = 2;
    ctx.stroke();

    const title = rep.passed
      ? (rep.waivedByWill ? ('第 ' + rep.day + ' 天 · 铁匠遗嘱免怒！') : ('第 ' + rep.day + ' 天 · 纳贡达标！'))
      : ('第 ' + rep.day + ' 天 · 纳贡不足！巨龙怒气 +1');
    drawText(ctx, title, W / 2, my + 38, { size: 16, bold: true, color: rep.passed ? '#6ee7b7' : '#fca5a5', align: 'center' });
    drawText(ctx, '本轮贡额：' + DATA.formatGold(rep.totalTribute) + ' / ' + DATA.formatGold(rep.target) + ' G', W / 2, my + 82, { size: 13, color: '#f3e4cc', align: 'center' });
    drawText(ctx, '上交剑转化金币：+' + DATA.formatGold(rep.goldEarned) + ' G', W / 2, my + 112, { size: 13, bold: true, color: '#facc15', align: 'center' });
    drawText(ctx, '第 ' + rep.nextDay + ' 天晨间已送达 3 把新剑', W / 2, my + 146, { size: 12, color: '#cbb79c', align: 'center' });
    if (rep.ghostArrived) {
      drawText(ctx, '👻 幽灵商人今日已到访「商贩」页！', W / 2, my + 176, { size: 13, bold: true, color: '#6ee7b7', align: 'center' });
    }

    roundRect(ctx, mx + 24, my + mh - 64, mw - 48, 44, 10);
    ctx.fillStyle = '#b45309';
    ctx.fill();
    drawText(ctx, '进入第 ' + rep.nextDay + ' 天', W / 2, my + mh - 42, { size: 14, bold: true, color: '#fde047', align: 'center' });
    this.addHit('close_day_report', mx + 24, my + mh - 64, mw - 48, 44);
  }

  _renderBossVictoryModal(ctx, W, H) {
    const st = this.engine.state;
    this._drawModalBackdrop(ctx, W, H);
    const mx = 24;
    const my = 200;
    const mw = W - 48;
    const mh = 340;
    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = '#1f160d';
    ctx.fill();
    ctx.strokeStyle = '#fde047';
    ctx.lineWidth = 2;
    ctx.stroke();

    drawText(ctx, '🏆 屠龙凯旋！契约粉碎！', W / 2, my + 42, { size: 20, bold: true, color: '#fde047', align: 'center' });
    drawText(ctx, '你用亲手锻造的神剑斩落了贪婪巨龙！', W / 2, my + 74, { size: 12, color: '#f3e4cc', align: 'center' });
    drawText(ctx, '最高剑等级：+' + st.stats.maxSwordLevel + ' · 最高剑值：' + DATA.formatGold(st.stats.maxSwordValue) + ' G', W / 2, my + 114, { size: 12, color: '#fde68a', align: 'center' });
    drawText(ctx, '总挥斩：' + st.boss.slashes + ' 次 · 造成伤害：' + st.boss.totalDamage, W / 2, my + 142, { size: 12, color: '#cbb79c', align: 'center' });

    roundRect(ctx, mx + 20, my + 190, mw - 40, 50, 10);
    ctx.fillStyle = '#059669';
    ctx.fill();
    drawText(ctx, '🔥 进入无尽模式（第 25 天起）', W / 2, my + 215, { size: 14, bold: true, color: '#ffffff', align: 'center' });
    this.addHit('continue_endless', mx + 20, my + 190, mw - 40, 50);

    roundRect(ctx, mx + 20, my + 254, mw - 40, 46, 10);
    ctx.fillStyle = '#92400e';
    ctx.fill();
    drawText(ctx, '开启新轮回', W / 2, my + 277, { size: 13, bold: true, color: '#fde047', align: 'center' });
    this.addHit('restart_run', mx + 20, my + 254, mw - 40, 46);
  }

  _renderBossDefeatModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const mx = 24;
    const my = 240;
    const mw = W - 48;
    const mh = 250;
    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = '#201010';
    ctx.fill();
    ctx.strokeStyle = '#ef4444';
    ctx.lineWidth = 2;
    ctx.stroke();

    drawText(ctx, '🔥 屠龙受挫', W / 2, my + 42, { size: 20, bold: true, color: '#fca5a5', align: 'center' });
    drawText(ctx, '已完成的第 24 天纳贡记录保留，可立刻重战！', W / 2, my + 80, { size: 12, color: '#f3e4cc', align: 'center' });

    roundRect(ctx, mx + 20, my + 124, mw - 40, 48, 10);
    ctx.fillStyle = '#b91c1c';
    ctx.fill();
    drawText(ctx, '⚔️ 重新迎战巨龙', W / 2, my + 148, { size: 14, bold: true, color: '#ffffff', align: 'center' });
    this.addHit('retry_boss', mx + 20, my + 124, mw - 40, 48);

    roundRect(ctx, mx + 20, my + 184, mw - 40, 42, 10);
    ctx.fillStyle = '#2c221d';
    ctx.fill();
    drawText(ctx, '开启新轮回', W / 2, my + 205, { size: 13, color: '#d8c7b0', align: 'center' });
    this.addHit('restart_run', mx + 20, my + 184, mw - 40, 42);
  }

  _renderGameOverModal(ctx, W, H) {
    const st = this.engine.state;
    this._drawModalBackdrop(ctx, W, H);
    const mx = 24;
    const my = 210;
    const mw = W - 48;
    const mh = 310;
    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = '#200f0f';
    ctx.fill();
    ctx.strokeStyle = '#ef4444';
    ctx.lineWidth = 2;
    ctx.stroke();

    drawText(ctx, '💀 巨龙降怒 · 本局终结', W / 2, my + 42, { size: 20, bold: true, color: '#ef4444', align: 'center' });
    drawText(ctx, '累计 3 次未达纳贡额度，铁匠铺毁于龙焰', W / 2, my + 74, { size: 12, color: '#fca5a5', align: 'center' });
    drawText(ctx, '坚持至第 ' + st.day + ' 天 · 达标 ' + st.stats.tributesMet + ' 次', W / 2, my + 114, { size: 13, color: '#f3e4cc', align: 'center' });
    drawText(ctx, '最高剑等级：+' + st.stats.maxSwordLevel + ' (' + DATA.formatGold(st.stats.maxSwordValue) + ' G)', W / 2, my + 144, { size: 13, color: '#fde047', align: 'center' });
    drawText(ctx, '总落锤：' + st.stats.totalStrikes + ' · 碎剑：' + st.stats.totalShatters, W / 2, my + 174, { size: 12, color: '#cbb79c', align: 'center' });

    roundRect(ctx, mx + 24, my + 226, mw - 48, 52, 12);
    ctx.fillStyle = '#b45309';
    ctx.fill();
    ctx.strokeStyle = '#fde047';
    ctx.stroke();
    drawText(ctx, '🔥 重开新轮回', W / 2, my + 252, { size: 15, bold: true, color: '#fde047', align: 'center' });
    this.addHit('restart_run', mx + 24, my + 226, mw - 48, 52);
  }

  _renderSimAdModal(ctx, W, H) {
    const ad = this.engine.simAd;
    this._drawModalBackdrop(ctx, W, H);
    const mx = 34;
    const my = 280;
    const mw = W - 68;
    const mh = 200;
    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = '#181412';
    ctx.fill();
    ctx.strokeStyle = '#fde047';
    ctx.lineWidth = 2;
    ctx.stroke();

    drawText(ctx, '▶ 激励视频预览（网页模拟）', W / 2, my + 40, { size: 15, bold: true, color: '#fde047', align: 'center' });
    drawText(ctx, '奖励：' + ad.reason, W / 2, my + 76, { size: 13, color: '#f3e4cc', align: 'center' });
    drawText(ctx, Math.max(0, ad.remaining).toFixed(1) + ' 秒后发放奖励…', W / 2, my + 114, { size: 16, bold: true, color: '#34d399', align: 'center' });

    roundRect(ctx, mx + 60, my + 144, mw - 120, 36, 8);
    ctx.fillStyle = '#2d221d';
    ctx.fill();
    drawText(ctx, '跳过取消', W / 2, my + 162, { size: 12, color: '#a8957e', align: 'center' });
    this.addHit('cancel_sim_ad', mx + 60, my + 144, mw - 120, 36);
  }

  _renderParticlesAndFloaters(ctx) {
    const eng = this.engine;
    for (let i = 0; i < eng.particles.length; i++) {
      const p = eng.particles[i];
      ctx.save();
      ctx.globalAlpha = Math.max(0, p.life / p.maxLife);
      ctx.fillStyle = p.color;
      ctx.fillRect(p.x - p.size / 2, p.y - p.size / 2, p.size, p.size);
      ctx.restore();
    }
    for (let i = 0; i < eng.floaters.length; i++) {
      const f = eng.floaters[i];
      ctx.save();
      ctx.globalAlpha = Math.max(0, Math.min(1, f.life / f.maxLife));
      drawText(ctx, f.text, f.x, f.y, { size: f.size, bold: true, color: f.color, align: 'center' });
      ctx.restore();
    }
  }

  _renderFlashAndToast(ctx, W, topSafe) {
    const eng = this.engine;
    if (eng.flashAlpha > 0 && eng.flashColor) {
      ctx.save();
      ctx.globalAlpha = eng.flashAlpha;
      ctx.fillStyle = eng.flashColor;
      ctx.fillRect(0, 0, W, this.view.logicalH);
      ctx.restore();
    }
    if (eng.toast) {
      const ty = topSafe + 82;
      roundRect(ctx, 26, ty, W - 52, 30, 8);
      ctx.fillStyle = 'rgba(20,14,10,0.92)';
      ctx.fill();
      ctx.strokeStyle = eng.toast.color;
      ctx.stroke();
      drawText(ctx, eng.toast.text, W / 2, ty + 15, {
        size: 11, bold: true, color: eng.toast.color, align: 'center', maxWidth: W - 68
      });
    }
  }
}

module.exports = { ForgeTaxRenderer };
