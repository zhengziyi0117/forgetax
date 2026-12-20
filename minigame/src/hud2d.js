'use strict';

const DATA = require('./data');

function roundRect(ctx, x, y, w, h, r) {
  const rad = Math.min(r || 8, w / 2, h / 2);
  ctx.beginPath();
  ctx.moveTo(x + rad, y);
  ctx.arcTo(x + w, y, x + w, y + h, rad);
  ctx.arcTo(x + w, y + h, x, y + h, rad);
  ctx.arcTo(x, y + h, x, y, rad);
  ctx.arcTo(x, y, x + w, y, rad);
  ctx.closePath();
}

function drawTextEllipsis(ctx, text, x, y, maxW) {
  const s = String(text || '');
  if (ctx.measureText(s).width <= maxW) {
    ctx.fillText(s, x, y);
    return;
  }
  let out = s;
  while (out.length > 1 && ctx.measureText(out + '…').width > maxW) {
    out = out.slice(0, -1);
  }
  ctx.fillText(out + '…', x, y);
}

class Hud2D {
  constructor(platform, view, engine) {
    this.platform = platform;
    this.view = view;
    this.engine = engine;
    this.station = 'forge';
    this.merchantOpen = false;
    this.hitboxes = [];

    // Offscreen 2D canvas scaled by dpr (capped at 2 for crisp HUD & fast WebGL upload)
    this.dpr = Math.min(view.dpr || 2, 2);
    this.canvas = platform.createOffscreenCanvas(
      Math.round(view.logicalW * this.dpr),
      Math.round(view.logicalH * this.dpr)
    );
    this.ctx = this.canvas ? this.canvas.getContext('2d') : null;
  }

  addHit(id, x, y, w, h, data) {
    this.hitboxes.push({ id, x, y, w, h, data: data || null });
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

  hasBlockingModal() {
    const st = this.engine.state;
    return !!(
      this.engine.simAd ||
      st.starterRelicChoices ||
      st.pendingShatter ||
      this.engine.swordPaymentModal ||
      this.engine.relicReplaceModal ||
      this.merchantOpen ||
      st.dayReport ||
      st.gameOver ||
      (st.boss && (st.boss.victory || st.boss.defeat))
    );
  }

  render(station, merchantOpen) {
    if (!this.ctx) return;
    this.station = station || 'forge';
    this.merchantOpen = !!merchantOpen;
    this.hitboxes = [];

    const ctx = this.ctx;
    const W = this.view.logicalW;
    const H = this.view.logicalH;
    const topSafe = this.view.topSafe || 10;
    const botSafe = this.view.bottomSafe || 10;
    const st = this.engine.state;

    ctx.save();
    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
    ctx.clearRect(0, 0, W, H);
    ctx.textBaseline = 'middle';

    // Flash tint on big forge outcomes / frenzy
    if (this.engine.flashAlpha > 0.01) {
      ctx.save();
      ctx.globalAlpha = Math.min(0.28, this.engine.flashAlpha);
      ctx.fillStyle = this.engine.flashColor || '#fde047';
      ctx.fillRect(0, 0, W, H);
      ctx.restore();
    }

    // 1. Top slim bar
    if (st.boss && st.boss.active) {
      this._drawBossTopHud(ctx, W, topSafe);
      this._drawBossBottomHud(ctx, W, H, botSafe);
    } else {
      this._drawTopBar(ctx, W, topSafe);

      // 2. Station-specific compact overlays (leaving >65% center open for 3D scene!)
      if (this.station === 'forge') {
        this._drawForgeOverlay(ctx, W, H, topSafe, botSafe);
      } else if (this.station === 'furnace') {
        this._drawFurnaceOverlay(ctx, W, H, topSafe, botSafe);
      } else if (this.station === 'altar') {
        this._drawAltarOverlay(ctx, W, H, topSafe, botSafe);
      } else if (this.station === 'relics') {
        this._drawRelicsOverlay(ctx, W, H, topSafe, botSafe);
      }

      // 3. Compact Sword Rack Strip + 4-Station Camera Switcher
      this._drawSwordStrip(ctx, W, H - botSafe - 114);
      this._drawBottomNav(ctx, W, H - botSafe - 54);
    }

    // 4. Floating texts (forge outcomes / damage numbers)
    this._drawFloaters(ctx, W);

    // 5. Modals (rendered on top with dark glass backdrop)
    if (st.starterRelicChoices) {
      this._drawStarterRelicModal(ctx, W, H);
    } else if (st.pendingShatter) {
      this._drawShatterRescueModal(ctx, W, H);
    } else if (this.engine.relicReplaceModal) {
      this._drawRelicReplaceModal(ctx, W, H);
    } else if (this.engine.swordPaymentModal) {
      this._drawSwordPaymentModal(ctx, W, H);
    } else if (this.merchantOpen && st.ghostMerchant.active) {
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

    // 6. Toast banner
    if (this.engine.toast && this.engine.toastTimer > 0) {
      this._drawToast(ctx, W, topSafe + 150);
    }

    ctx.restore();
  }

  _drawTopBar(ctx, W, topSafe) {
    const st = this.engine.state;
    const y = topSafe + 2;
    const h = 44;

    roundRect(ctx, 8, y, W - 16, h, 12);
    ctx.fillStyle = 'rgba(15, 12, 22, 0.78)';
    ctx.fill();
    ctx.strokeStyle = 'rgba(251, 191, 36, 0.32)';
    ctx.lineWidth = 1;
    ctx.stroke();

    // Left: Day + 3 Dragon Rage orbs
    ctx.fillStyle = '#fde68a';
    ctx.font = 'bold 13px sans-serif';
    ctx.textAlign = 'left';
    const dayStr = st.endlessMode ? ('无尽 D' + st.day) : ('第 ' + st.day + '/24 天');
    ctx.fillText(dayStr, 18, y + 15);

    // 3 Dragon Rage orbs
    for (let i = 0; i < DATA.MAX_DRAGON_RAGE; i++) {
      const lit = i < st.dragonRage;
      ctx.beginPath();
      ctx.arc(23 + i * 14, y + 32, 4.5, 0, Math.PI * 2);
      ctx.fillStyle = lit ? '#ef4444' : 'rgba(255,255,255,0.16)';
      ctx.fill();
      if (lit) {
        ctx.strokeStyle = '#fca5a5';
        ctx.lineWidth = 1;
        ctx.stroke();
      }
    }
    ctx.fillStyle = '#9ca3af';
    ctx.font = '10px sans-serif';
    ctx.fillText('龙怒', 62, y + 32);

    // Center: Tribute progress pill
    const sum = this.engine.getAltarSummary();
    const met = sum.totalTribute >= sum.target;
    roundRect(ctx, 108, y + 6, 152, 32, 9);
    ctx.fillStyle = met ? 'rgba(16, 185, 129, 0.25)' : 'rgba(245, 158, 11, 0.16)';
    ctx.fill();
    ctx.strokeStyle = met ? '#34d399' : 'rgba(251, 191, 36, 0.45)';
    ctx.lineWidth = 1;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = met ? '#6ee7b7' : '#fcd34d';
    ctx.font = 'bold 11px sans-serif';
    ctx.fillText((met ? '✓ 贡额已达标' : '今日贡额'), 184, y + 15);
    ctx.fillStyle = '#f8fafc';
    ctx.font = 'bold 11px sans-serif';
    ctx.fillText(DATA.formatGold(sum.totalTribute) + ' / ' + DATA.formatGold(sum.target), 184, y + 30);

    // Right: Gold + Mute button
    ctx.textAlign = 'right';
    ctx.fillStyle = '#fbbf24';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText(DATA.formatGold(st.gold) + 'G', W - 48, y + 22);

    // Mute button
    const mx = W - 42;
    const my = y + 7;
    roundRect(ctx, mx, my, 30, 30, 8);
    ctx.fillStyle = 'rgba(255,255,255,0.09)';
    ctx.fill();
    ctx.textAlign = 'center';
    ctx.fillStyle = '#e2e8f0';
    ctx.font = '14px sans-serif';
    ctx.fillText(this.engine.sound && this.engine.sound.muted ? '🔇' : '🔊', mx + 15, my + 16);
    this.addHit('toggle_mute', mx, my, 30, 30);
  }

  _drawForgeOverlay(ctx, W, H, topSafe, botSafe) {
    const sw = this.engine.getSelectedSword();
    const y0 = topSafe + 52;

    if (!sw) {
      roundRect(ctx, 24, y0, W - 48, 38, 10);
      ctx.fillStyle = 'rgba(15, 12, 22, 0.78)';
      ctx.fill();
      ctx.textAlign = 'center';
      ctx.fillStyle = '#fca5a5';
      ctx.font = 'bold 13px sans-serif';
      ctx.fillText('铁砧上暂无剑胚，请前往贡台摇铃结束今日', W / 2, y0 + 19);
      return;
    }

    const tier = DATA.getSwordVisualTier(sw.level);
    const val = this.engine.getSwordValue(sw);
    const tickets = this.engine.getEffectiveTickets(sw);
    const inFrenzy = this.engine.isFrenzyActiveOn(sw);
    const reqPips = this.engine.getFrenzyRequiredPips();

    // Compact Sword Title + 5-State Live Probability Card
    roundRect(ctx, 10, y0, W - 20, 92, 12);
    ctx.fillStyle = inFrenzy ? 'rgba(69, 39, 5, 0.84)' : 'rgba(15, 12, 22, 0.76)';
    ctx.fill();
    ctx.strokeStyle = inFrenzy ? '#fde047' : 'rgba(255, 255, 255, 0.16)';
    ctx.lineWidth = inFrenzy ? 1.5 : 1;
    ctx.stroke();

    // Row 1: Sword Name, Level, Value, Preheat badge
    ctx.textAlign = 'left';
    ctx.fillStyle = tier.color || '#f8fafc';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText('+' + sw.level + ' ' + (tier.title || tier.name || '凡铁剑'), 20, y0 + 17);

    if (sw.preheatLeft > 0) {
      roundRect(ctx, 146, y0 + 7, 74, 19, 6);
      ctx.fillStyle = 'rgba(234, 88, 12, 0.35)';
      ctx.fill();
      ctx.strokeStyle = '#fb923c';
      ctx.lineWidth = 1;
      ctx.stroke();
      ctx.textAlign = 'center';
      ctx.fillStyle = '#fed7aa';
      ctx.font = 'bold 10px sans-serif';
      ctx.fillText('🔥免碎×' + sw.preheatLeft, 183, y0 + 17);
    }

    ctx.textAlign = 'right';
    ctx.fillStyle = '#fde047';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText(DATA.formatGold(val) + ' G', W - 20, y0 + 17);

    // Row 2: 5-State Live Probability Pills (明牌 1000 签)
    const states = [
      { label: '破坏', val: tickets.shatter, bg: 'rgba(239,68,68,0.22)', fg: '#fca5a5', bd: '#ef4444' },
      { label: '损伤', val: tickets.damage,  bg: 'rgba(249,115,22,0.20)', fg: '#fdba74', bd: '#f97316' },
      { label: '维持', val: tickets.maintain,bg: 'rgba(148,163,184,0.18)',fg: '#cbd5e1', bd: '#64748b' },
      { label: '成功', val: tickets.success, bg: 'rgba(16,185,129,0.22)', fg: '#6ee7b7', bd: '#10b981' },
      { label: '大成', val: tickets.great,   bg: 'rgba(250,204,21,0.24)', fg: '#fef08a', bd: '#eab308' }
    ];
    const pillW = (W - 36 - 16) / 5;
    for (let i = 0; i < 5; i++) {
      const s = states[i];
      const px = 18 + i * (pillW + 4);
      const py = y0 + 31;
      roundRect(ctx, px, py, pillW, 34, 7);
      ctx.fillStyle = s.bg;
      ctx.fill();
      ctx.strokeStyle = s.bd;
      ctx.lineWidth = 0.8;
      ctx.stroke();

      ctx.textAlign = 'center';
      ctx.fillStyle = s.fg;
      ctx.font = 'bold 10px sans-serif';
      ctx.fillText(s.label, px + pillW / 2, py + 11);
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 11px sans-serif';
      ctx.fillText(DATA.formatPct(s.val), px + pillW / 2, py + 25);
    }

    // Row 3: Compact 10-pip Frenzy bar (or blazing countdown)
    const fy = y0 + 72;
    if (inFrenzy) {
      const frac = Math.max(0, Math.min(1, this.engine.state.frenzy.timeLeft / Math.max(0.1, this.engine.state.frenzy.duration)));
      roundRect(ctx, 18, fy, W - 36, 14, 7);
      ctx.fillStyle = 'rgba(0,0,0,0.45)';
      ctx.fill();
      roundRect(ctx, 18, fy, (W - 36) * frac, 14, 7);
      ctx.fillStyle = '#facc15';
      ctx.fill();
      ctx.textAlign = 'center';
      ctx.fillStyle = '#1c1917';
      ctx.font = 'bold 10px sans-serif';
      ctx.fillText('⚡ 入神狂敲中！0%破坏 · ' + this.engine.state.frenzy.timeLeft.toFixed(1) + 's', W / 2, fy + 7.5);
    } else {
      ctx.textAlign = 'left';
      ctx.fillStyle = '#fde68a';
      ctx.font = 'bold 10px sans-serif';
      ctx.fillText('入神', 18, fy + 7);
      const barX = 48;
      const barW = W - 66;
      const gap = 3;
      const pw = (barW - gap * (reqPips - 1)) / reqPips;
      for (let i = 0; i < reqPips; i++) {
        const lit = i < sw.frenzyPips;
        roundRect(ctx, barX + i * (pw + gap), fy + 2, pw, 10, 3);
        ctx.fillStyle = lit ? '#facc15' : 'rgba(255,255,255,0.14)';
        ctx.fill();
      }
    }

    // Floating compact action bar right above Sword Strip
    const ay = H - botSafe - 160;
    const strikeW = 178;
    const strikeX = W / 2 - strikeW / 2;
    roundRect(ctx, strikeX, ay, strikeW, 38, 19);
    ctx.fillStyle = inFrenzy ? 'rgba(234, 179, 8, 0.94)' : 'rgba(217, 119, 6, 0.88)';
    ctx.fill();
    ctx.strokeStyle = inFrenzy ? '#fef08a' : '#fcd34d';
    ctx.lineWidth = 1.5;
    ctx.stroke();
    ctx.textAlign = 'center';
    ctx.fillStyle = inFrenzy ? '#1c1917' : '#ffffff';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText(inFrenzy ? '⚡ 狂敲锻打！' : '🔨 点击铁砧落锤', W / 2, ay + 19);
    this.addHit('strike', strikeX, ay, strikeW, 38);

    // Left quick button: Preheat shortcut (if unhammered) or Altar toggle
    const lx = 12;
    const lw = 84;
    if (sw.strikes === 0 && sw.preheatLeft <= 0) {
      roundRect(ctx, lx, ay + 2, lw, 34, 10);
      ctx.fillStyle = 'rgba(194, 65, 12, 0.82)';
      ctx.fill();
      ctx.strokeStyle = '#fb923c';
      ctx.lineWidth = 1;
      ctx.stroke();
      ctx.fillStyle = '#ffedd5';
      ctx.font = 'bold 11px sans-serif';
      ctx.fillText('🔥 去预热', lx + lw / 2, ay + 19);
      this.addHit('goto_furnace', lx, ay + 2, lw, 34);
    } else {
      roundRect(ctx, lx, ay + 2, lw, 34, 10);
      ctx.fillStyle = sw.onAltar ? 'rgba(16, 185, 129, 0.78)' : 'rgba(30, 41, 59, 0.8)';
      ctx.fill();
      ctx.strokeStyle = sw.onAltar ? '#6ee7b7' : 'rgba(255,255,255,0.22)';
      ctx.lineWidth = 1;
      ctx.stroke();
      ctx.fillStyle = '#f8fafc';
      ctx.font = 'bold 11px sans-serif';
      ctx.fillText(sw.onAltar ? '✓ 已上贡台' : '⚖️ 摆上贡台', lx + lw / 2, ay + 19);
      this.addHit('toggle_altar_selected', lx, ay + 2, lw, 34);
    }

    // Right quick consumable button (Regret Clock or Cool Stardust)
    const rx = W - 96;
    const items = this.engine.state.items;
    if (items.regret_clock > 0 && this.engine.state.prevStrikeSnapshot) {
      roundRect(ctx, rx, ay + 2, 84, 34, 10);
      ctx.fillStyle = 'rgba(124, 58, 237, 0.84)';
      ctx.fill();
      ctx.strokeStyle = '#c4b5fd';
      ctx.lineWidth = 1;
      ctx.stroke();
      ctx.fillStyle = '#f5f3ff';
      ctx.font = 'bold 11px sans-serif';
      ctx.fillText('⏳发条×' + items.regret_clock, rx + 42, ay + 19);
      this.addHit('use_regret', rx, ay + 2, 84, 34);
    } else if (items.cool_stardust > 0) {
      roundRect(ctx, rx, ay + 2, 84, 34, 10);
      ctx.fillStyle = 'rgba(14, 116, 144, 0.84)';
      ctx.fill();
      ctx.strokeStyle = '#67e8f9';
      ctx.lineWidth = 1;
      ctx.stroke();
      ctx.fillStyle = '#ecfeff';
      ctx.font = 'bold 11px sans-serif';
      ctx.fillText('✨星屑×' + items.cool_stardust, rx + 42, ay + 19);
      this.addHit('use_stardust', rx, ay + 2, 84, 34);
    }
  }

  _drawFurnaceOverlay(ctx, W, H, topSafe, botSafe) {
    const sw = this.engine.getSelectedSword();
    const y0 = topSafe + 54;
    roundRect(ctx, 20, y0, W - 40, 44, 11);
    ctx.fillStyle = 'rgba(20, 12, 10, 0.78)';
    ctx.fill();
    ctx.strokeStyle = 'rgba(251, 146, 60, 0.5)';
    ctx.lineWidth = 1;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#fed7aa';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText('🔥 炽焰熔炉 · 预热护剑', W / 2, y0 + 15);
    ctx.fillStyle = '#fdba74';
    ctx.font = '11px sans-serif';
    const preStrikes = this.engine.getPreheatStrikes();
    ctx.fillText('将未敲击的新剑烧红，前 ' + preStrikes + ' 锤破坏率归 0%', W / 2, y0 + 32);

    const ay = H - botSafe - 160;
    const canPreheat = !!(sw && sw.strikes === 0 && sw.preheatLeft <= 0);
    roundRect(ctx, 56, ay, W - 112, 38, 19);
    ctx.fillStyle = canPreheat ? 'rgba(234, 88, 12, 0.92)' : 'rgba(51, 65, 85, 0.78)';
    ctx.fill();
    ctx.strokeStyle = canPreheat ? '#fdba74' : 'rgba(255,255,255,0.2)';
    ctx.lineWidth = 1.4;
    ctx.stroke();

    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 13px sans-serif';
    let label = '暂无可用剑胚';
    if (sw) {
      if (sw.preheatLeft > 0) label = '🔥 已预热（剩余 ' + sw.preheatLeft + ' 锤免碎）';
      else if (sw.strikes > 0) label = '已敲击过的剑无法预热';
      else label = '🔥 点击熔炉预热此剑';
    }
    ctx.fillText(label, W / 2, ay + 19);
    if (canPreheat) this.addHit('preheat', 56, ay, W - 112, 38);
  }

  _drawAltarOverlay(ctx, W, H, topSafe, botSafe) {
    const sum = this.engine.getAltarSummary();
    const met = sum.totalTribute >= sum.target;
    const y0 = topSafe + 54;

    roundRect(ctx, 14, y0, W - 28, 48, 11);
    ctx.fillStyle = 'rgba(18, 14, 24, 0.80)';
    ctx.fill();
    ctx.strokeStyle = met ? '#34d399' : 'rgba(251, 191, 36, 0.45)';
    ctx.lineWidth = 1.2;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = met ? '#6ee7b7' : '#fde68a';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText('🔔 巨龙贡台 · 已摆 ' + (sum.altarCount || 0) + ' 把剑', W / 2, y0 + 16);
    ctx.fillStyle = '#e2e8f0';
    ctx.font = '11px sans-serif';
    ctx.fillText('点击下方剑架可随时摆上/取回，摇铃后上交剑将全额换为金币', W / 2, y0 + 34);

    // Ring Bell button above sword rack
    const ay = H - botSafe - 160;
    roundRect(ctx, 56, ay, W - 112, 38, 19);
    ctx.fillStyle = met ? 'rgba(16, 185, 129, 0.92)' : 'rgba(217, 119, 6, 0.90)';
    ctx.fill();
    ctx.strokeStyle = met ? '#a7f3d0' : '#fde68a';
    ctx.lineWidth = 1.5;
    ctx.stroke();
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText(met ? '🔔 摇响贡铃 · 纳贡晋级！' : '🔔 摇响贡铃（贡额不足将加龙怒）', W / 2, ay + 19);
    this.addHit('ring_bell', 56, ay, W - 112, 38);
  }

  _drawRelicsOverlay(ctx, W, H, topSafe, botSafe) {
    const st = this.engine.state;
    const y0 = topSafe + 52;

    // Header pill: Relic Rack count + Reroll buttons
    roundRect(ctx, 10, y0, W - 20, 36, 10);
    ctx.fillStyle = 'rgba(15, 12, 22, 0.80)';
    ctx.fill();
    ctx.strokeStyle = 'rgba(251, 191, 36, 0.35)';
    ctx.lineWidth = 1;
    ctx.stroke();

    ctx.textAlign = 'left';
    ctx.fillStyle = '#fde68a';
    ctx.font = 'bold 12px sans-serif';
    ctx.fillText('🏺 遗物机（1剑=1剑币） · 架 ' + st.relics.length + '/' + DATA.MAX_RELIC_SLOTS, 18, y0 + 18);

    const rerollCost = this.engine.getRerollCost();
    const rbx = W - 134;
    roundRect(ctx, rbx, y0 + 5, 62, 26, 7);
    ctx.fillStyle = st.gold >= rerollCost ? 'rgba(217, 119, 6, 0.85)' : 'rgba(71, 85, 105, 0.6)';
    ctx.fill();
    ctx.textAlign = 'center';
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 10px sans-serif';
    ctx.fillText('刷新 ' + rerollCost + 'G', rbx + 31, y0 + 18);
    this.addHit('reroll_gold', rbx, y0 + 5, 62, 26);

    const abx = W - 68;
    roundRect(ctx, abx, y0 + 5, 52, 26, 7);
    ctx.fillStyle = !st.adRerollUsedToday ? 'rgba(124, 58, 237, 0.85)' : 'rgba(71, 85, 105, 0.5)';
    ctx.fill();
    ctx.fillStyle = '#f5f3ff';
    ctx.fillText(!st.adRerollUsedToday ? '免费刷' : '已用', abx + 26, y0 + 18);
    if (!st.adRerollUsedToday) this.addHit('reroll_ad', abx, y0 + 5, 52, 26);

    // Compact 3-chamber cards near bottom above sword rack (leaving 3D machine clearly visible!)
    const cy = H - botSafe - 208;
    const cw = (W - 28 - 12) / 3;
    for (let i = 0; i < 3; i++) {
      const slot = st.shopRelics[i];
      if (!slot) continue;
      const relic = DATA.RELIC_MAP[slot.id];
      if (!relic) continue;
      const x = 14 + i * (cw + 6);
      const rColor = relic.rarity === 'legendary' ? '#fbbf24' : (relic.rarity === 'rare' ? '#c084fc' : '#38bdf8');

      roundRect(ctx, x, cy, cw, 86, 10);
      ctx.fillStyle = slot.bought ? 'rgba(15, 23, 42, 0.55)' : 'rgba(15, 12, 22, 0.84)';
      ctx.fill();
      ctx.strokeStyle = slot.bought ? 'rgba(255,255,255,0.12)' : rColor;
      ctx.lineWidth = 1.2;
      ctx.stroke();

      ctx.textAlign = 'center';
      ctx.fillStyle = slot.bought ? '#64748b' : rColor;
      ctx.font = 'bold 11px sans-serif';
      drawTextEllipsis(ctx, relic.name, x + cw / 2, cy + 16, cw - 8);

      ctx.fillStyle = '#cbd5e1';
      ctx.font = '9.5px sans-serif';
      const desc = relic.desc || '';
      drawTextEllipsis(ctx, desc.slice(0, 12), x + cw / 2, cy + 34, cw - 8);
      if (desc.length > 12) {
        drawTextEllipsis(ctx, desc.slice(12, 26), x + cw / 2, cy + 48, cw - 8);
      }

      // Buy button (costs 1 sword)
      roundRect(ctx, x + 8, cy + 59, cw - 16, 21, 6);
      ctx.fillStyle = slot.bought ? 'rgba(51,65,85,0.5)' : 'rgba(217, 119, 6, 0.9)';
      ctx.fill();
      ctx.fillStyle = slot.bought ? '#94a3b8' : '#ffffff';
      ctx.font = 'bold 10px sans-serif';
      ctx.fillText(slot.bought ? '已兑换' : ('⚔️ ' + (relic.costSwords || 1) + '剑换取'), x + cw / 2, cy + 70);
      if (!slot.bought) {
        this.addHit('buy_relic_open', x, cy, cw, 86, { relicId: relic.id });
      }
    }
  }

  _drawSwordStrip(ctx, W, y) {
    const swords = this.engine.state.swords;
    const selId = this.engine.state.selectedSwordId;
    const h = 54;

    roundRect(ctx, 8, y, W - 16, h, 10);
    ctx.fillStyle = 'rgba(12, 10, 18, 0.80)';
    ctx.fill();
    ctx.strokeStyle = 'rgba(255,255,255,0.14)';
    ctx.lineWidth = 1;
    ctx.stroke();

    if (swords.length === 0) {
      ctx.textAlign = 'center';
      ctx.fillStyle = '#94a3b8';
      ctx.font = '12px sans-serif';
      ctx.fillText('剑架已空', W / 2, y + h / 2);
      return;
    }

    const maxShow = Math.min(swords.length, 6);
    const pad = 6;
    const cardW = Math.min(76, (W - 24 - pad * (maxShow - 1)) / maxShow);
    const totalW = maxShow * cardW + (maxShow - 1) * pad;
    const startX = (W - totalW) / 2;

    for (let i = 0; i < maxShow; i++) {
      const sw = swords[i];
      const cx = startX + i * (cardW + pad);
      const isSel = sw.id === selId;
      const tier = DATA.getSwordVisualTier(sw.level);

      roundRect(ctx, cx, y + 5, cardW, h - 10, 8);
      ctx.fillStyle = sw.onAltar
        ? 'rgba(16, 185, 129, 0.28)'
        : (isSel ? 'rgba(251, 191, 36, 0.24)' : 'rgba(30, 26, 40, 0.85)');
      ctx.fill();
      ctx.strokeStyle = isSel ? '#fde047' : (sw.onAltar ? '#34d399' : 'rgba(255,255,255,0.15)');
      ctx.lineWidth = isSel ? 1.5 : 1;
      ctx.stroke();

      ctx.textAlign = 'center';
      ctx.fillStyle = tier.color || '#f8fafc';
      ctx.font = 'bold 12px sans-serif';
      ctx.fillText('+' + sw.level + (sw.preheatLeft > 0 ? '🔥' : ''), cx + cardW / 2, y + 19);

      ctx.fillStyle = sw.onAltar ? '#6ee7b7' : '#cbd5e1';
      ctx.font = '10px sans-serif';
      ctx.fillText(sw.onAltar ? '贡台' : DATA.formatGold(this.engine.getSwordValue(sw)), cx + cardW / 2, y + 36);

      // In Altar station, tapping sword toggles it directly on/off the 3D altar!
      if (this.station === 'altar') {
        this.addHit('toggle_altar', cx, y + 5, cardW, h - 10, { swordId: sw.id });
      } else {
        this.addHit('select_sword', cx, y + 5, cardW, h - 10, { swordId: sw.id });
      }
    }
  }

  _drawBottomNav(ctx, W, y) {
    const ghostActive = !!(this.engine.state.ghostMerchant && this.engine.state.ghostMerchant.active);
    const tabs = [
      { id: 'station_furnace', key: 'furnace', label: '🔥熔炉' },
      { id: 'station_forge',   key: 'forge',   label: '🔨铁砧' },
      { id: 'station_altar',   key: 'altar',   label: '🔔贡台' },
      { id: 'station_relics',  key: 'relics',  label: '🏺遗物' }
    ];
    if (ghostActive) {
      tabs.push({ id: 'open_merchant', key: 'merchant', label: '👻商贩' });
    }

    const n = tabs.length;
    const gap = 6;
    const bw = (W - 16 - gap * (n - 1)) / n;
    for (let i = 0; i < n; i++) {
      const t = tabs[i];
      const bx = 8 + i * (bw + gap);
      const active = (t.key === this.station) || (t.key === 'merchant' && this.merchantOpen);
      roundRect(ctx, bx, y, bw, 46, 11);
      ctx.fillStyle = active ? 'rgba(217, 119, 6, 0.92)' : 'rgba(15, 12, 22, 0.84)';
      ctx.fill();
      ctx.strokeStyle = active ? '#fef08a' : (t.key === 'merchant' ? '#a855f7' : 'rgba(255,255,255,0.18)');
      ctx.lineWidth = active ? 1.5 : 1;
      ctx.stroke();

      ctx.textAlign = 'center';
      ctx.fillStyle = active ? '#ffffff' : '#e2e8f0';
      ctx.font = 'bold 12px sans-serif';
      ctx.fillText(t.label, bx + bw / 2, y + 23);
      this.addHit(t.id, bx, y, bw, 46);
    }
  }

  _drawBossTopHud(ctx, W, topSafe) {
    const b = this.engine.state.boss;
    const y = topSafe + 4;
    roundRect(ctx, 10, y, W - 20, 74, 12);
    ctx.fillStyle = 'rgba(20, 8, 12, 0.84)';
    ctx.fill();
    ctx.strokeStyle = '#ef4444';
    ctx.lineWidth = 1.4;
    ctx.stroke();

    ctx.textAlign = 'left';
    ctx.fillStyle = '#fca5a5';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText('🐉 贪婪巨龙 · 最终屠龙战', 20, y + 17);

    ctx.textAlign = 'right';
    ctx.fillStyle = '#fde68a';
    ctx.font = 'bold 12px sans-serif';
    ctx.fillText('⏱ ' + Math.ceil(b.timeLeft) + 's', W - 20, y + 17);

    // Dragon HP bar
    const hpFrac = Math.max(0, b.hp / Math.max(1, b.maxHp));
    roundRect(ctx, 20, y + 28, W - 40, 16, 8);
    ctx.fillStyle = 'rgba(0,0,0,0.6)';
    ctx.fill();
    roundRect(ctx, 20, y + 28, (W - 40) * hpFrac, 16, 8);
    ctx.fillStyle = '#ef4444';
    ctx.fill();
    ctx.textAlign = 'center';
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 10px sans-serif';
    ctx.fillText('龙血 ' + Math.ceil(b.hp) + ' / ' + b.maxHp, W / 2, y + 36);

    // Player HP bar
    const pFrac = Math.max(0, b.playerHp / Math.max(1, b.playerMaxHp));
    roundRect(ctx, 20, y + 50, W - 40, 14, 7);
    ctx.fillStyle = 'rgba(0,0,0,0.6)';
    ctx.fill();
    roundRect(ctx, 20, y + 50, (W - 40) * pFrac, 14, 7);
    ctx.fillStyle = '#10b981';
    ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.fillText('铁匠生命 ' + Math.ceil(b.playerHp) + ' / ' + b.playerMaxHp, W / 2, y + 57);
  }

  _drawBossBottomHud(ctx, W, H, botSafe) {
    const b = this.engine.state.boss;
    const sw = this.engine.getBossSword();
    const atk = sw ? DATA.getBossAttackPower(this.engine.getSwordValue(sw)) : 10;
    const y = H - botSafe - 110;

    // Attack + Ultimate buttons
    const canUlt = !!(sw && sw.level >= 30 && b.ultCooldown <= 0);
    roundRect(ctx, 14, y, 176, 48, 14);
    ctx.fillStyle = 'rgba(220, 38, 38, 0.92)';
    ctx.fill();
    ctx.strokeStyle = '#fca5a5';
    ctx.lineWidth = 1.5;
    ctx.stroke();
    ctx.textAlign = 'center';
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText('⚔️ 挥剑斩龙 (-' + atk + ')', 102, y + 24);
    this.addHit('boss_attack', 14, y, 176, 48);

    roundRect(ctx, 200, y, 176, 48, 14);
    ctx.fillStyle = canUlt ? 'rgba(234, 179, 8, 0.95)' : 'rgba(51, 65, 85, 0.78)';
    ctx.fill();
    ctx.strokeStyle = canUlt ? '#fef08a' : 'rgba(255,255,255,0.2)';
    ctx.lineWidth = 1.5;
    ctx.stroke();
    ctx.fillStyle = canUlt ? '#1c1917' : '#cbd5e1';
    ctx.font = 'bold 13px sans-serif';
    const ultText = !sw || sw.level < 30 ? '✨ 弑龙圣斩 (+30解锁)'
      : (b.ultCooldown > 0 ? ('冷却 ' + b.ultCooldown.toFixed(1) + 's') : '✨ 弑龙圣斩！');
    ctx.fillText(ultText, 288, y + 24);
    if (canUlt) this.addHit('boss_ultimate', 200, y, 176, 48);

    // Boss sword switcher pills
    const swords = this.engine.state.swords.slice(0, 5);
    const sy = y + 58;
    const pw = (W - 28 - (swords.length - 1) * 6) / Math.max(1, swords.length);
    for (let i = 0; i < swords.length; i++) {
      const s = swords[i];
      const px = 14 + i * (pw + 6);
      const isSel = sw && s.id === sw.id;
      roundRect(ctx, px, sy, pw, 38, 8);
      ctx.fillStyle = isSel ? 'rgba(251, 191, 36, 0.35)' : 'rgba(15, 12, 22, 0.8)';
      ctx.fill();
      ctx.strokeStyle = isSel ? '#fde047' : 'rgba(255,255,255,0.2)';
      ctx.stroke();
      ctx.fillStyle = '#f8fafc';
      ctx.font = 'bold 12px sans-serif';
      ctx.fillText('+' + s.level, px + pw / 2, sy + 19);
      this.addHit('boss_select_sword', px, sy, pw, 38, { swordId: s.id });
    }
  }

  _drawFloaters(ctx, W) {
    const fl = this.engine.floaters || [];
    ctx.textAlign = 'center';
    for (let i = 0; i < fl.length; i++) {
      const f = fl[i];
      ctx.save();
      ctx.globalAlpha = Math.max(0, Math.min(1, f.life));
      ctx.font = 'bold ' + (f.size || 16) + 'px sans-serif';
      ctx.strokeStyle = 'rgba(0,0,0,0.85)';
      ctx.lineWidth = 3.5;
      ctx.strokeText(f.text, f.x, f.y);
      ctx.fillStyle = f.color || '#fde047';
      ctx.fillText(f.text, f.x, f.y);
      ctx.restore();
    }
  }

  _drawToast(ctx, W, y) {
    const raw = this.engine.toast; const text = typeof raw === 'string' ? raw : (raw && raw.text ? raw.text : ''); if (!text) return;
    ctx.font = 'bold 12px sans-serif';
    const tw = Math.min(W - 36, ctx.measureText(text).width + 28);
    roundRect(ctx, W / 2 - tw / 2, y, tw, 30, 15);
    ctx.fillStyle = 'rgba(15, 12, 22, 0.92)';
    ctx.fill();
    ctx.strokeStyle = '#fbbf24';
    ctx.lineWidth = 1;
    ctx.stroke();
    ctx.textAlign = 'center';
    ctx.fillStyle = '#fef3c7';
    ctx.fillText(text, W / 2, y + 15);
  }

  _drawModalBackdrop(ctx, W, H) {
    ctx.fillStyle = 'rgba(8, 6, 12, 0.72)';
    ctx.fillRect(0, 0, W, H);
  }

  _drawStarterRelicModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const choices = this.engine.state.starterRelicChoices || [];
    const mx = 18;
    const mw = W - 36;
    const mh = 390;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(20, 16, 28, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#f59e0b';
    ctx.lineWidth = 1.6;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#fde68a';
    ctx.font = 'bold 18px sans-serif';
    ctx.fillText('契约开启 · 选择初始遗物', W / 2, my + 30);
    ctx.fillStyle = '#94a3b8';
    ctx.font = '12px sans-serif';
    ctx.fillText('24 天巨龙纳贡契约开始，免费 3 选 1 奠定锻造流派', W / 2, my + 54);

    for (let i = 0; i < choices.length; i++) {
      const rid = choices[i];
      const r = DATA.RELIC_MAP[rid];
      if (!r) continue;
      const cy = my + 78 + i * 98;
      const rCol = r.rarity === 'legendary' ? '#fbbf24' : (r.rarity === 'rare' ? '#c084fc' : '#38bdf8');
      roundRect(ctx, mx + 14, cy, mw - 28, 84, 12);
      ctx.fillStyle = 'rgba(34, 28, 48, 0.92)';
      ctx.fill();
      ctx.strokeStyle = rCol;
      ctx.lineWidth = 1.3;
      ctx.stroke();

      ctx.textAlign = 'left';
      ctx.fillStyle = rCol;
      ctx.font = 'bold 15px sans-serif';
      ctx.fillText(r.name, mx + 28, cy + 24);
      ctx.fillStyle = '#e2e8f0';
      ctx.font = '12px sans-serif';
      drawTextEllipsis(ctx, r.desc, mx + 28, cy + 52, mw - 120);

      roundRect(ctx, mx + mw - 88, cy + 24, 62, 34, 9);
      ctx.fillStyle = '#d97706';
      ctx.fill();
      ctx.textAlign = 'center';
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 12px sans-serif';
      ctx.fillText('选择', mx + mw - 57, cy + 41);

      this.addHit('pick_starter', mx + 14, cy, mw - 28, 84, { relicId: rid });
    }
  }

  _drawShatterRescueModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const p = this.engine.state.pendingShatter;
    const items = this.engine.state.items;
    const mx = 22;
    const mw = W - 44;
    const mh = 320;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(28, 12, 16, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#ef4444';
    ctx.lineWidth = 1.8;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#fca5a5';
    ctx.font = 'bold 18px sans-serif';
    ctx.fillText('💥 剑身崩裂！挽回抉择', W / 2, my + 32);
    ctx.fillStyle = '#e2e8f0';
    ctx.font = '13px sans-serif';
    ctx.fillText('+' + (p.level || 0) + ' 神剑（峰值 ' + DATA.formatGold(p.peakValue || 0) + 'G）即将粉碎', W / 2, my + 58);

    let by = my + 84;
    if (items.dragon_scale > 0) {
      roundRect(ctx, mx + 20, by, mw - 40, 44, 10);
      ctx.fillStyle = '#d97706';
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 13px sans-serif';
      ctx.fillText('🐉 消耗「裂开的龙鳞」护剑（余 ' + items.dragon_scale + '）', W / 2, by + 22);
      this.addHit('rescue_scale', mx + 20, by, mw - 40, 44);
      by += 54;
    }
    if (items.regret_clock > 0) {
      roundRect(ctx, mx + 20, by, mw - 40, 44, 10);
      ctx.fillStyle = '#7c3aed';
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 13px sans-serif';
      ctx.fillText('⏳ 消耗「悔恨的发条」回溯（余 ' + items.regret_clock + '）', W / 2, by + 22);
      this.addHit('rescue_clock', mx + 20, by, mw - 40, 44);
      by += 54;
    }
    if (!this.engine.state.adRescueUsedToday) {
      roundRect(ctx, mx + 20, by, mw - 40, 44, 10);
      ctx.fillStyle = '#059669';
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 13px sans-serif';
      ctx.fillText('📺 激励视频重铸保剑（今日 1 次）', W / 2, by + 22);
      this.addHit('rescue_ad', mx + 20, by, mw - 40, 44);
      by += 54;
    }

    roundRect(ctx, mx + 20, my + mh - 56, mw - 40, 40, 10);
    ctx.fillStyle = 'rgba(71, 85, 105, 0.75)';
    ctx.fill();
    ctx.fillStyle = '#cbd5e1';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText('接受碎裂', W / 2, my + mh - 36);
    this.addHit('confirm_shatter', mx + 20, my + mh - 56, mw - 40, 40);
  }

  _drawSwordPaymentModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const modal = this.engine.swordPaymentModal;
    const relic = DATA.RELIC_MAP[modal.relicId];
    const swords = this.engine.state.swords;
    const need = modal.need || 1;
    const mx = 18;
    const mw = W - 36;
    const mh = 370;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(20, 16, 28, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#f59e0b';
    ctx.lineWidth = 1.6;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#fde68a';
    ctx.font = 'bold 16px sans-serif';
    ctx.fillText('⚔️ 投入实体剑兑换遗物', W / 2, my + 28);
    ctx.fillStyle = '#cbd5e1';
    ctx.font = '12px sans-serif';
    ctx.fillText((relic ? relic.name : '') + ' · 需投入 ' + need + ' 把剑（已选 ' + modal.selectedIds.length + '/' + need + '）', W / 2, my + 50);

    const cols = 3;
    const cw = (mw - 40 - 12) / cols;
    for (let i = 0; i < Math.min(swords.length, 6); i++) {
      const sw = swords[i];
      const r = Math.floor(i / cols);
      const c = i % cols;
      const sx = mx + 20 + c * (cw + 6);
      const sy = my + 74 + r * 78;
      const picked = modal.selectedIds.indexOf(sw.id) !== -1;

      roundRect(ctx, sx, sy, cw, 68, 10);
      ctx.fillStyle = picked ? 'rgba(245, 158, 11, 0.35)' : 'rgba(34, 28, 48, 0.9)';
      ctx.fill();
      ctx.strokeStyle = picked ? '#fde047' : 'rgba(255,255,255,0.18)';
      ctx.lineWidth = picked ? 2 : 1;
      ctx.stroke();

      ctx.fillStyle = '#f8fafc';
      ctx.font = 'bold 14px sans-serif';
      ctx.fillText('+' + sw.level, sx + cw / 2, sy + 24);
      ctx.fillStyle = '#cbd5e1';
      ctx.font = '11px sans-serif';
      ctx.fillText(DATA.formatGold(this.engine.getSwordValue(sw)) + 'G', sx + cw / 2, sy + 46);
      this.addHit('toggle_pay_sword', sx, sy, cw, 68, { swordId: sw.id });
    }

    const ready = modal.selectedIds.length === need;
    roundRect(ctx, mx + 20, my + mh - 62, (mw - 50) / 2, 42, 10);
    ctx.fillStyle = 'rgba(71, 85, 105, 0.8)';
    ctx.fill();
    ctx.fillStyle = '#e2e8f0';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText('取消', mx + 20 + (mw - 50) / 4, my + mh - 41);
    this.addHit('close_pay_modal', mx + 20, my + mh - 62, (mw - 50) / 2, 42);

    const bx = mx + 30 + (mw - 50) / 2;
    roundRect(ctx, bx, my + mh - 62, (mw - 50) / 2, 42, 10);
    ctx.fillStyle = ready ? '#d97706' : 'rgba(71, 85, 105, 0.5)';
    ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.fillText('确认投入兑换', bx + (mw - 50) / 4, my + mh - 41);
    if (ready) this.addHit('confirm_pay_relic', bx, my + mh - 62, (mw - 50) / 2, 42);
  }

  _drawRelicReplaceModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const modal = this.engine.relicReplaceModal;
    const relics = this.engine.state.relics;
    const mx = 16;
    const mw = W - 32;
    const mh = 420;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(20, 16, 28, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#c084fc';
    ctx.lineWidth = 1.6;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#e9d5ff';
    ctx.font = 'bold 16px sans-serif';
    ctx.fillText('遗物架已满（8/8）· 选择弃置旧遗物', W / 2, my + 28);

    const cols = 2;
    const cw = (mw - 36 - 8) / 2;
    for (let i = 0; i < relics.length; i++) {
      const r = DATA.RELIC_MAP[relics[i]];
      if (!r) continue;
      const row = Math.floor(i / 2);
      const col = i % 2;
      const x = mx + 18 + col * (cw + 8);
      const y = my + 56 + row * 72;
      roundRect(ctx, x, y, cw, 62, 10);
      ctx.fillStyle = 'rgba(34, 28, 48, 0.92)';
      ctx.fill();
      ctx.strokeStyle = 'rgba(255,255,255,0.22)';
      ctx.stroke();
      ctx.fillStyle = '#fde68a';
      ctx.font = 'bold 12px sans-serif';
      drawTextEllipsis(ctx, r.name, x + cw / 2, y + 22, cw - 12);
      ctx.fillStyle = '#fca5a5';
      ctx.font = '11px sans-serif';
      ctx.fillText('点击弃置并替换', x + cw / 2, y + 44);
      this.addHit('confirm_replace_relic', x, y, cw, 62, { discardRelicId: r.id });
    }

    roundRect(ctx, mx + 60, my + mh - 52, mw - 120, 38, 10);
    ctx.fillStyle = 'rgba(71, 85, 105, 0.85)';
    ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText('取消', W / 2, my + mh - 33);
    this.addHit('close_replace_modal', mx + 60, my + mh - 52, mw - 120, 38);
  }

  _drawGhostMerchantModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const st = this.engine.state;
    const mx = 16;
    const mw = W - 32;
    const mh = 440;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(18, 12, 32, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#a855f7';
    ctx.lineWidth = 1.6;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#e9d5ff';
    ctx.font = 'bold 17px sans-serif';
    ctx.fillText('👻 幽灵商人 · 金币黑市', W / 2, my + 28);
    ctx.fillStyle = '#fbbf24';
    ctx.font = 'bold 12px sans-serif';
    ctx.fillText('当前金币：' + DATA.formatGold(st.gold) + ' G（每 3 天来访）', W / 2, my + 50);

    for (let i = 0; i < DATA.GHOST_ITEMS.length; i++) {
      const item = DATA.GHOST_ITEMS[i];
      const left = st.ghostMerchant.stock[item.id] || 0;
      const price = DATA.getGhostItemPrice(item, st.day);
      const iy = my + 68 + i * 62;

      roundRect(ctx, mx + 14, iy, mw - 28, 54, 10);
      ctx.fillStyle = 'rgba(34, 24, 54, 0.9)';
      ctx.fill();
      ctx.strokeStyle = 'rgba(168, 85, 247, 0.35)';
      ctx.stroke();

      ctx.textAlign = 'left';
      ctx.fillStyle = '#f8fafc';
      ctx.font = 'bold 13px sans-serif';
      ctx.fillText(item.name + ' (余' + left + ')', mx + 24, iy + 18);
      ctx.fillStyle = '#cbd5e1';
      ctx.font = '10.5px sans-serif';
      drawTextEllipsis(ctx, item.desc, mx + 24, iy + 38, mw - 126);

      const canBuy = left > 0 && st.gold >= price;
      roundRect(ctx, mx + mw - 94, iy + 11, 70, 32, 8);
      ctx.fillStyle = canBuy ? '#9333ea' : 'rgba(71, 85, 105, 0.5)';
      ctx.fill();
      ctx.textAlign = 'center';
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 11px sans-serif';
      ctx.fillText(left > 0 ? (DATA.formatGold(price) + 'G') : '售罄', mx + mw - 59, iy + 27);
      if (canBuy) this.addHit('buy_ghost', mx + mw - 94, iy + 11, 70, 32, { itemId: item.id });
    }

    roundRect(ctx, mx + 70, my + mh - 48, mw - 140, 36, 10);
    ctx.fillStyle = 'rgba(71, 85, 105, 0.85)';
    ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText('关闭黑市', W / 2, my + mh - 30);
    this.addHit('close_merchant', mx + 70, my + mh - 48, mw - 140, 36);
  }

  _drawDayReportModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const r = this.engine.state.dayReport;
    const mx = 24;
    const mw = W - 48;
    const mh = 290;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(20, 16, 28, 0.96)';
    ctx.fill();
    ctx.strokeStyle = r.passed ? '#10b981' : '#ef4444';
    ctx.lineWidth = 1.8;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = r.passed ? '#6ee7b7' : '#fca5a5';
    ctx.font = 'bold 19px sans-serif';
    ctx.fillText(r.passed ? ('✓ 第 ' + r.day + ' 天纳贡通过！') : ('🔥 第 ' + r.day + ' 天纳贡不足！'), W / 2, my + 36);

    ctx.fillStyle = '#e2e8f0';
    ctx.font = '13px sans-serif';
    ctx.fillText('上交贡额：' + DATA.formatGold(r.totalTribute) + ' / ' + DATA.formatGold(r.target) + ' G', W / 2, my + 78);
    ctx.fillStyle = '#fde047';
    ctx.fillText('获得金币：+' + DATA.formatGold(r.goldEarned) + ' G', W / 2, my + 108);
    ctx.fillStyle = r.passed ? '#94a3b8' : '#fca5a5';
    ctx.fillText('巨龙怒气：' + r.dragonRage + ' / ' + DATA.MAX_DRAGON_RAGE, W / 2, my + 138);

    if (r.ghostArrived) {
      ctx.fillStyle = '#d8b4fe';
      ctx.font = 'bold 13px sans-serif';
      ctx.fillText('👻 幽灵商人今日已到访工坊！', W / 2, my + 172);
    }

    const btnId = r.gameOver ? 'restart_run' : 'close_day_report';
    roundRect(ctx, mx + 44, my + mh - 64, mw - 88, 44, 12);
    ctx.fillStyle = r.gameOver ? '#dc2626' : '#d97706';
    ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText(r.gameOver ? '巨龙震怒 · 重新开局' : ('进入第 ' + r.nextDay + ' 天（领 3 把新剑）'), W / 2, my + mh - 42);
    this.addHit(btnId, mx + 44, my + mh - 64, mw - 88, 44);
  }

  _drawBossResultModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const b = this.engine.state.boss;
    const mx = 24;
    const mw = W - 48;
    const mh = 270;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(20, 16, 28, 0.96)';
    ctx.fill();
    ctx.strokeStyle = b.victory ? '#fde047' : '#ef4444';
    ctx.lineWidth = 2;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = b.victory ? '#fde047' : '#fca5a5';
    ctx.font = 'bold 20px sans-serif';
    ctx.fillText(b.victory ? '🏆 屠龙成功！契约粉碎！' : '💀 屠龙失败', W / 2, my + 42);

    ctx.fillStyle = '#e2e8f0';
    ctx.font = '13px sans-serif';
    ctx.fillText('累计斩击：' + b.slashes + ' 次 · 总伤害：' + b.totalDamage, W / 2, my + 90);

    if (b.victory) {
      roundRect(ctx, mx + 30, my + 132, mw - 60, 44, 12);
      ctx.fillStyle = '#059669';
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 14px sans-serif';
      ctx.fillText('进入无尽模式（继续冲击 +30 神剑）', W / 2, my + 154);
      this.addHit('continue_endless', mx + 30, my + 132, mw - 60, 44);
    } else {
      roundRect(ctx, mx + 30, my + 132, mw - 60, 44, 12);
      ctx.fillStyle = '#d97706';
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 14px sans-serif';
      ctx.fillText('重战贪婪巨龙', W / 2, my + 154);
      this.addHit('retry_boss', mx + 30, my + 132, mw - 60, 44);
    }

    roundRect(ctx, mx + 30, my + 190, mw - 60, 40, 10);
    ctx.fillStyle = 'rgba(71, 85, 105, 0.8)';
    ctx.fill();
    ctx.fillStyle = '#e2e8f0';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText('重开新局', W / 2, my + 210);
    this.addHit('restart_run', mx + 30, my + 190, mw - 60, 40);
  }

  _drawGameOverModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const mx = 28;
    const mw = W - 56;
    const mh = 220;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 16);
    ctx.fillStyle = 'rgba(28, 10, 14, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#ef4444';
    ctx.lineWidth = 1.8;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#fca5a5';
    ctx.font = 'bold 20px sans-serif';
    ctx.fillText('🔥 巨龙震怒 · 工坊覆灭', W / 2, my + 48);
    ctx.fillStyle = '#e2e8f0';
    ctx.font = '13px sans-serif';
    ctx.fillText('累计 3 次未达贡额，契约终结于第 ' + this.engine.state.day + ' 天', W / 2, my + 92);

    roundRect(ctx, mx + 44, my + 140, mw - 88, 46, 12);
    ctx.fillStyle = '#dc2626';
    ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText('重铸新局', W / 2, my + 163);
    this.addHit('restart_run', mx + 44, my + 140, mw - 88, 46);
  }

  _drawSimulatedAdModal(ctx, W, H) {
    this._drawModalBackdrop(ctx, W, H);
    const ad = this.engine.simAd;
    const mx = 34;
    const mw = W - 68;
    const mh = 180;
    const my = (H - mh) / 2;

    roundRect(ctx, mx, my, mw, mh, 14);
    ctx.fillStyle = 'rgba(15, 23, 42, 0.96)';
    ctx.fill();
    ctx.strokeStyle = '#38bdf8';
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.fillStyle = '#7dd3fc';
    ctx.font = 'bold 15px sans-serif';
    ctx.fillText('📺 激励视频预览模拟', W / 2, my + 38);
    ctx.fillStyle = '#e2e8f0';
    ctx.font = '13px sans-serif';
    ctx.fillText(ad.reason || '奖励发放中…', W / 2, my + 74);
    ctx.fillStyle = '#fde047';
    ctx.font = 'bold 18px sans-serif';
    ctx.fillText(Math.max(0, ad.timeLeft).toFixed(1) + 's', W / 2, my + 108);

    roundRect(ctx, mx + 70, my + 132, mw - 140, 32, 8);
    ctx.fillStyle = 'rgba(71, 85, 105, 0.8)';
    ctx.fill();
    ctx.fillStyle = '#cbd5e1';
    ctx.font = '12px sans-serif';
    ctx.fillText('放弃奖励', W / 2, my + 148);
    this.addHit('cancel_sim_ad', mx + 70, my + 132, mw - 140, 32);
  }
}

module.exports = { Hud2D };
