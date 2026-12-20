'use strict';

const { SWORDS, UPGRADES, RELICS, getUpgradeCost } = require('./data');

// 根据炉温 (0~100°C) 返回高温发光颜色
function getTempColor(temp) {
  if (temp < 25) return { hex: '#7a828c', glow: 'rgba(130, 140, 155, 0.15)', label: '冷铁' };
  if (temp < 55) return { hex: '#d94b38', glow: 'rgba(217, 75, 56, 0.35)', label: '樱红' };
  if (temp < 82) return { hex: '#ff8c2e', glow: 'rgba(255, 140, 46, 0.50)', label: '炽橙' };
  return { hex: '#fff0a6', glow: 'rgba(255, 240, 166, 0.72)', label: '白炽' };
}

function roundRect(ctx, x, y, w, h, r) {
  const rad = Math.min(r, w / 2, h / 2);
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

function wrapText(ctx, text, x, y, maxWidth, lineHeight) {
  let line = '';
  let curY = y;
  for (let i = 0; i < text.length; i++) {
    const test = line + text[i];
    if (ctx.measureText(test).width > maxWidth && line.length > 0) {
      ctx.fillText(line, x, curY);
      line = text[i];
      curY += lineHeight;
    } else {
      line = test;
    }
  }
  if (line) ctx.fillText(line, x, curY);
  return curY;
}

class ForgeRenderer {
  constructor(view, engine, avatarImg) {
    this.view = view;
    this.engine = engine;
    this.avatarImg = avatarImg || null;
    this.hitRegions = [];
    this.emberSeeds = [];
    for (let i = 0; i < 24; i++) {
      this.emberSeeds.push({
        x: Math.random(),
        y: Math.random(),
        spd: 0.14 + Math.random() * 0.25,
        size: 1.2 + Math.random() * 2.2,
        phase: Math.random() * Math.PI * 2
      });
    }
  }

  setAvatar(img) {
    this.avatarImg = img;
  }

  addHit(id, x, y, w, h, action, payload) {
    this.hitRegions.push({ id, x, y, w, h, action, payload });
  }

  hitTest(x, y) {
    // 反向遍历确保最上层弹窗按钮优先命中
    for (let i = this.hitRegions.length - 1; i >= 0; i--) {
      const r = this.hitRegions[i];
      if (x >= r.x && x <= r.x + r.w && y >= r.y && y <= r.y + r.h) {
        return r;
      }
    }
    return null;
  }

  render() {
    const { ctx, logicalW: W, logicalH: H, scaleX, scaleY, topSafe, bottomSafe } = this.view;
    const eng = this.engine;
    this.hitRegions = [];

    ctx.save();
    ctx.setTransform(scaleX, 0, 0, scaleY, 0, 0);

    // 震屏偏移
    if (eng.shakeTime > 0) {
      const sx = (Math.random() - 0.5) * 2 * eng.shakeIntensity;
      const sy = (Math.random() - 0.5) * 2 * eng.shakeIntensity;
      ctx.translate(sx, sy);
    }

    // 1. 深墨铁铺背景
    const bgGrad = ctx.createLinearGradient(0, 0, 0, H);
    bgGrad.addColorStop(0, '#120e0c');
    bgGrad.addColorStop(0.45, '#1c1410');
    bgGrad.addColorStop(1, '#100c0a');
    ctx.fillStyle = bgGrad;
    ctx.fillRect(0, 0, W, H);

    // 顶部信息栏
    this._drawTopBar(ctx, W, topSafe);
    // 每日纳贡条
    this._drawTributeStrip(ctx, W, topSafe + 56);

    const contentTop = topSafe + 92;
    const navH = 60;
    const contentBottom = H - bottomSafe - navH - 4;
    const contentH = contentBottom - contentTop;

    // 2. 当前页签内容
    if (eng.activeTab === 'forge') {
      this._drawForgeTab(ctx, W, contentTop, contentH);
    } else if (eng.activeTab === 'orders') {
      this._drawOrdersTab(ctx, W, contentTop, contentH);
    } else if (eng.activeTab === 'mastery') {
      this._drawMasteryTab(ctx, W, contentTop, contentH);
    } else if (eng.activeTab === 'codex') {
      this._drawCodexTab(ctx, W, contentTop, contentH);
    } else if (eng.activeTab === 'trial') {
      this._drawTrialTab(ctx, W, contentTop, contentH);
    }

    // 3. 粒子与飘字
    this._drawParticlesAndTexts(ctx);

    // 4. 底部导航栏
    this._drawBottomNav(ctx, W, H - bottomSafe - navH, navH);

    // 5. 屏幕闪光
    if (eng.flashAlpha > 0.01) {
      ctx.save();
      ctx.globalAlpha = eng.flashAlpha * 0.45;
      ctx.fillStyle = eng.flashColor;
      ctx.fillRect(0, 0, W, H);
      ctx.restore();
    }

    // 6. 弹窗层（按优先级）
    if (eng.selectedCodexTier) {
      this._drawCodexModal(ctx, W, H, eng.selectedCodexTier);
    }
    if (eng.ghostShop.open) {
      this._drawGhostShopModal(ctx, W, H);
    }
    if (eng.daySummary) {
      this._drawDaySummaryModal(ctx, W, H);
    }
    if (eng.pendingRescue) {
      this._drawRescueModal(ctx, W, H);
    }
    if (eng.adSim && eng.adSim.active) {
      this._drawAdSimModal(ctx, W, H);
    }

    // 7. Toast 轻提示
    if (eng.toast) {
      this._drawToast(ctx, W, contentTop + 14, eng.toast.text);
    }

    ctx.restore();
  }

  // ---- 顶部状态栏 ----
  _drawTopBar(ctx, W, topY) {
    const eng = this.engine;
    const barH = 48;

    // 头像徽章
    const avX = 14;
    const avY = topY + 6;
    const avR = 18;
    ctx.save();
    ctx.beginPath();
    ctx.arc(avX + avR, avY + avR, avR, 0, Math.PI * 2);
    ctx.closePath();
    ctx.clip();
    if (this.avatarImg && this.avatarImg.complete && this.avatarImg.naturalWidth > 0) {
      ctx.drawImage(this.avatarImg, avX, avY, avR * 2, avR * 2);
    } else {
      ctx.fillStyle = '#3a261b';
      ctx.fillRect(avX, avY, avR * 2, avR * 2);
      ctx.fillStyle = '#f5c469';
      ctx.font = 'bold 16px sans-serif';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText('剑', avX + avR, avY + avR);
    }
    ctx.restore();

    ctx.strokeStyle = '#d49a45';
    ctx.lineWidth = 1.6;
    ctx.beginPath();
    ctx.arc(avX + avR, avY + avR, avR, 0, Math.PI * 2);
    ctx.stroke();

    // 标题与天数
    ctx.textAlign = 'left';
    ctx.textBaseline = 'middle';
    ctx.fillStyle = '#f5e6cc';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText('第 ' + eng.day + ' 日', 58, topY + 17);

    if (eng.isGhostMerchantHere()) {
      roundRect(ctx, 56, topY + 28, 72, 18, 9);
      ctx.fillStyle = '#3a1f4d';
      ctx.fill();
      ctx.strokeStyle = '#b97aff';
      ctx.lineWidth = 1;
      ctx.stroke();
      ctx.fillStyle = '#e6c8ff';
      ctx.font = 'bold 10px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText('幽灵商人来访', 92, topY + 37);
      this.addHit('ghost_open', 52, topY + 24, 80, 26, 'openGhost');
    } else {
      ctx.fillStyle = '#9e8b76';
      ctx.font = '10px sans-serif';
      ctx.fillText('铁匠造剑铺', 58, topY + 35);
    }

    // 银两胶囊
    const goldW = 88;
    const goldX = W - 196;
    roundRect(ctx, goldX, topY + 10, goldW, 28, 14);
    ctx.fillStyle = 'rgba(42, 31, 22, 0.92)';
    ctx.fill();
    ctx.strokeStyle = '#9c7838';
    ctx.lineWidth = 1;
    ctx.stroke();
    ctx.fillStyle = '#ffd666';
    ctx.font = 'bold 12px sans-serif';
    ctx.textAlign = 'left';
    ctx.fillText('银', goldX + 10, topY + 24);
    ctx.fillStyle = '#fff3d6';
    ctx.textAlign = 'right';
    ctx.fillText(this._fmtNum(eng.gold), goldX + goldW - 10, topY + 24);

    // 裂龙鳞胶囊
    const scaleW = 54;
    const scaleX = W - 102;
    roundRect(ctx, scaleX, topY + 10, scaleW, 28, 14);
    ctx.fillStyle = 'rgba(24, 42, 46, 0.92)';
    ctx.fill();
    ctx.strokeStyle = '#4cb8c4';
    ctx.lineWidth = 1;
    ctx.stroke();
    ctx.fillStyle = '#6cf0f5';
    ctx.font = 'bold 12px sans-serif';
    ctx.textAlign = 'left';
    ctx.fillText('鳞', scaleX + 9, topY + 24);
    ctx.fillStyle = '#e3feff';
    ctx.textAlign = 'right';
    ctx.fillText(String(eng.scales), scaleX + scaleW - 9, topY + 24);

    // 静音按钮
    const muteBtnX = W - 42;
    roundRect(ctx, muteBtnX, topY + 10, 28, 28, 14);
    ctx.fillStyle = 'rgba(40, 32, 26, 0.9)';
    ctx.fill();
    ctx.strokeStyle = '#6e5a47';
    ctx.lineWidth = 1;
    ctx.stroke();
    ctx.fillStyle = eng.audio && eng.audio.muted ? '#7a6d60' : '#f2d399';
    ctx.font = 'bold 12px sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText(eng.audio && eng.audio.muted ? '静' : '音', muteBtnX + 14, topY + 24);
    this.addHit('toggle_mute', muteBtnX - 2, topY + 6, 34, 34, 'toggleMute');

    return barH;
  }

  // ---- 每日纳贡条 ----
  _drawTributeStrip(ctx, W, y) {
    const eng = this.engine;
    const pad = 14;
    const barW = W - pad * 2;
    const barH = 28;
    const ratio = Math.min(1, eng.dayEarned / Math.max(1, eng.dayTribute));
    const canSettle = eng.canSettleDay();

    roundRect(ctx, pad, y, barW, barH, 8);
    ctx.fillStyle = 'rgba(30, 23, 18, 0.92)';
    ctx.fill();
    ctx.strokeStyle = canSettle ? '#f5c451' : '#4a3828';
    ctx.lineWidth = canSettle ? 1.4 : 1;
    ctx.stroke();

    // 进度填充
    const fillW = Math.max(0, (barW - 86) * ratio);
    if (fillW > 2) {
      roundRect(ctx, pad + 2, y + 2, fillW, barH - 4, 6);
      const grad = ctx.createLinearGradient(pad, y, pad + barW, y);
      grad.addColorStop(0, canSettle ? '#c98a22' : '#7a4522');
      grad.addColorStop(1, canSettle ? '#ffdd73' : '#d47e36');
      ctx.fillStyle = grad;
      ctx.fill();
    }

    ctx.textAlign = 'left';
    ctx.textBaseline = 'middle';
    ctx.fillStyle = '#fff3dc';
    ctx.font = 'bold 11px sans-serif';
    ctx.fillText('今日纳贡 ' + this._fmtNum(eng.dayEarned) + ' / ' + this._fmtNum(eng.dayTribute) + ' 两', pad + 10, y + barH / 2);

    // 右侧结算按钮
    const btnW = 78;
    const btnX = W - pad - btnW - 2;
    roundRect(ctx, btnX, y + 3, btnW, barH - 6, 6);
    ctx.fillStyle = canSettle ? '#e6a82e' : '#382c23';
    ctx.fill();
    ctx.fillStyle = canSettle ? '#1a1108' : '#9c8b78';
    ctx.font = 'bold 11px sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText(canSettle ? '纳贡结算' : Math.floor(ratio * 100) + '%', btnX + btnW / 2, y + barH / 2);
    if (canSettle) {
      this.addHit('settle_day', btnX - 4, y, btnW + 6, barH, 'settleDay');
    }
  }

  // ---- 打铁主界面 ----
  _drawForgeTab(ctx, W, topY, H) {
    const eng = this.engine;
    const sword = SWORDS[eng.swordTier];
    const odds = eng.getForgeOdds('normal');
    const tempInfo = getTempColor(eng.temp);

    // 1. 剑名与阶位横幅
    const headerY = topY + 2;
    roundRect(ctx, 14, headerY, W - 28, 40, 10);
    ctx.fillStyle = 'rgba(34, 25, 19, 0.9)';
    ctx.fill();
    ctx.strokeStyle = eng.tranceHitsLeft > 0 ? '#ffe066' : '#574230';
    ctx.lineWidth = eng.tranceHitsLeft > 0 ? 1.6 : 1;
    ctx.stroke();

    // 品阶印章
    roundRect(ctx, 22, headerY + 7, 26, 26, 6);
    ctx.fillStyle = sword.rarityColor;
    ctx.fill();
    ctx.fillStyle = '#18110c';
    ctx.font = 'bold 13px sans-serif';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(sword.rarity, 35, headerY + 20);

    ctx.textAlign = 'left';
    ctx.fillStyle = '#fff5e4';
    ctx.font = 'bold 15px sans-serif';
    ctx.fillText(sword.name, 56, headerY + 15);
    ctx.fillStyle = '#b09d87';
    ctx.font = '11px sans-serif';
    ctx.fillText('第 ' + sword.tier + ' 阶 · ' + sword.title, 56, headerY + 31);

    // 右侧入神或连击标
    if (eng.tranceHitsLeft > 0) {
      roundRect(ctx, W - 126, headerY + 8, 104, 24, 12);
      ctx.fillStyle = 'rgba(255, 220, 90, 0.2)';
      ctx.fill();
      ctx.strokeStyle = '#ffe066';
      ctx.lineWidth = 1.2;
      ctx.stroke();
      ctx.fillStyle = '#ffe785';
      ctx.font = 'bold 11px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText('入神免碎 ×' + eng.tranceHitsLeft, W - 74, headerY + 20);
    } else if (eng.combo > 0) {
      ctx.textAlign = 'right';
      ctx.fillStyle = '#ffbe55';
      ctx.font = 'bold 12px sans-serif';
      ctx.fillText('黄金连击 ×' + eng.combo, W - 24, headerY + 20);
    }

    // 2. 铁铺炉台舞台（自适应高度）
    const stageY = headerY + 46;
    const stageH = Math.max(195, Math.min(255, H - 348));
    roundRect(ctx, 14, stageY, W - 28, stageH, 14);
    ctx.save();
    ctx.clip();

    // 炉膛深色背景 + 动态炉火辉光
    const glowIntensity = 0.22 + (eng.temp / 100) * 0.65 + eng.bellowsAnim * 0.18;
    const hearthGrad = ctx.createRadialGradient(W / 2, stageY + stageH * 0.72, 16, W / 2, stageY + stageH * 0.55, stageH * 0.85);
    hearthGrad.addColorStop(0, eng.temp > 75 ? 'rgba(255, 196, 82, ' + Math.min(0.85, glowIntensity) + ')' : 'rgba(235, 92, 34, ' + Math.min(0.75, glowIntensity) + ')');
    hearthGrad.addColorStop(0.55, 'rgba(92, 34, 18, 0.45)');
    hearthGrad.addColorStop(1, '#140f0c');
    ctx.fillStyle = hearthGrad;
    ctx.fillRect(14, stageY, W - 28, stageH);

    // 炉窑拱门剪影
    ctx.strokeStyle = 'rgba(255, 170, 90, 0.14)';
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(W / 2, stageY + stageH * 0.88, 128, Math.PI, 0);
    ctx.stroke();

    // 漂浮火星
    for (let i = 0; i < this.emberSeeds.length; i++) {
      const e = this.emberSeeds[i];
      const py = stageY + stageH - (((e.y + eng.time * e.spd * (0.6 + eng.temp / 100)) % 1) * stageH);
      const px = 28 + e.x * (W - 56) + Math.sin(eng.time * 2.2 + e.phase) * 8;
      ctx.globalAlpha = 0.25 + (eng.temp / 100) * 0.65;
      ctx.fillStyle = eng.temp > 78 ? '#fff0a6' : '#ff8c38';
      ctx.beginPath();
      ctx.arc(px, py, e.size, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.globalAlpha = 1;

    // 入神金光法阵
    if (eng.tranceHitsLeft > 0) {
      ctx.save();
      ctx.translate(W / 2, stageY + stageH * 0.48);
      ctx.rotate(eng.time * 0.5);
      ctx.strokeStyle = 'rgba(255, 224, 102, 0.38)';
      ctx.lineWidth = 1.6;
      ctx.setLineDash([8, 6]);
      ctx.beginPath();
      ctx.arc(0, 0, 74, 0, Math.PI * 2);
      ctx.stroke();
      ctx.restore();
    }

    // 铁砧
    const anvilY = stageY + stageH - 36;
    ctx.fillStyle = '#2d2927';
    ctx.beginPath();
    ctx.moveTo(W / 2 - 78, anvilY - 12);
    ctx.lineTo(W / 2 + 78, anvilY - 12);
    ctx.lineTo(W / 2 + 56, anvilY + 6);
    ctx.lineTo(W / 2 + 42, anvilY + 26);
    ctx.lineTo(W / 2 - 42, anvilY + 26);
    ctx.lineTo(W / 2 - 56, anvilY + 6);
    ctx.closePath();
    ctx.fill();
    ctx.strokeStyle = '#5c544e';
    ctx.lineWidth = 1.2;
    ctx.stroke();

    // 铁砧高光
    ctx.fillStyle = 'rgba(255, 195, 120, 0.16)';
    ctx.fillRect(W / 2 - 68, anvilY - 12, 136, 4);

    // 左侧风箱剪影（随鼓风动画缩放）
    const bScale = 1 - eng.bellowsAnim * 0.16;
    ctx.save();
    ctx.translate(58, anvilY + 2);
    ctx.scale(1, bScale);
    roundRect(ctx, -28, -18, 52, 30, 6);
    ctx.fillStyle = '#4a3121';
    ctx.fill();
    ctx.strokeStyle = '#8a5d3b';
    ctx.lineWidth = 1.2;
    ctx.stroke();
    ctx.fillStyle = '#c98e4b';
    ctx.font = 'bold 10px sans-serif';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText('风箱', -2, -3);
    ctx.restore();

    // 程序化绘制当前宝剑（横置悬浮于铁砧上方，随炉温发光）
    const swordCx = W / 2;
    const swordCy = stageY + stageH * 0.50;
    const hover = Math.sin(eng.time * 3.0) * 3;
    this.drawSword(ctx, swordCx, swordCy + hover, sword, eng.temp, 1.05, { horizontal: true, inTrance: eng.tranceHitsLeft > 0 });

    // 右侧铁锤（落锤时猛砸向下）
    ctx.save();
    const hAngle = eng.hammerAnim > 0
      ? -0.95 + Math.sin(eng.hammerAnim * Math.PI) * 1.45
      : -0.78 + Math.sin(eng.time * 2.4) * 0.05;
    ctx.translate(W - 64, stageY + stageH * 0.44);
    ctx.rotate(hAngle);
    // 锤柄
    ctx.fillStyle = '#7d5230';
    roundRect(ctx, -4, -10, 8, 66, 3);
    ctx.fill();
    // 锤头
    ctx.fillStyle = '#474c54';
    roundRect(ctx, -22, -26, 44, 22, 5);
    ctx.fill();
    ctx.strokeStyle = '#9aa3b0';
    ctx.lineWidth = 1.2;
    ctx.stroke();
    ctx.restore();

    // 左侧炉温计
    const thX = 26;
    const thY = stageY + 18;
    const thH = stageH - 72;
    roundRect(ctx, thX, thY, 12, thH, 6);
    ctx.fillStyle = 'rgba(15, 11, 9, 0.85)';
    ctx.fill();
    ctx.strokeStyle = '#6b533e';
    ctx.lineWidth = 1;
    ctx.stroke();
    const fillH = Math.max(4, (thH - 4) * (eng.temp / 100));
    roundRect(ctx, thX + 2, thY + thH - 2 - fillH, 8, fillH, 4);
    ctx.fillStyle = tempInfo.hex;
    ctx.fill();

    ctx.textAlign = 'left';
    ctx.fillStyle = tempInfo.hex;
    ctx.font = 'bold 11px sans-serif';
    ctx.fillText(Math.round(eng.temp) + '°C ' + tempInfo.label, thX, thY - 7);

    ctx.restore();
    // 舞台边框
    roundRect(ctx, 14, stageY, W - 28, stageH, 14);
    ctx.strokeStyle = eng.temp > 75 ? 'rgba(255, 198, 92, 0.55)' : '#4d3a2b';
    ctx.lineWidth = 1.3;
    ctx.stroke();

    // 3. 明牌数值卡片（成功率 / 碎裂率 / 当前售价 / 下阶售价）
    const oddsY = stageY + stageH + 10;
    const oddsH = 58;
    roundRect(ctx, 14, oddsY, W - 28, oddsH, 10);
    ctx.fillStyle = 'rgba(32, 24, 18, 0.94)';
    ctx.fill();
    ctx.strokeStyle = '#5c4633';
    ctx.lineWidth = 1;
    ctx.stroke();

    const cols = [
      { label: '基础成功率', val: odds.canForge ? Math.round(odds.successRate * 100) + '%' : '已满阶', color: '#6ee7a8' },
      {
        label: '碎裂风险',
        val: !odds.canForge ? '0%' : eng.tranceHitsLeft > 0 ? '0% 免碎' : Math.round(odds.shatterRate * 100) + '%',
        color: eng.tranceHitsLeft > 0 ? '#ffe066' : odds.shatterRate > 0.2 ? '#ff7066' : '#f5b971'
      },
      { label: '当前售价', val: odds.currentPrice > 0 ? this._fmtNum(odds.currentPrice) + '两' : '—', color: '#ffd666' },
      { label: '下阶售价', val: odds.canForge ? this._fmtNum(odds.nextPrice) + '两' : '巅峰', color: '#ffea99' }
    ];
    const colW = (W - 28) / 4;
    for (let i = 0; i < 4; i++) {
      const cx = 14 + colW * i + colW / 2;
      if (i > 0) {
        ctx.strokeStyle = 'rgba(255, 220, 175, 0.1)';
        ctx.beginPath();
        ctx.moveTo(14 + colW * i, oddsY + 10);
        ctx.lineTo(14 + colW * i, oddsY + oddsH - 10);
        ctx.stroke();
      }
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillStyle = '#9e8b76';
      ctx.font = '10px sans-serif';
      ctx.fillText(cols[i].label, cx, oddsY + 18);
      ctx.fillStyle = cols[i].color;
      ctx.font = 'bold 14px sans-serif';
      ctx.fillText(cols[i].val, cx, oddsY + 40);
    }

    // 4. 入神槽
    const tranceY = oddsY + oddsH + 10;
    const tranceH = 22;
    roundRect(ctx, 14, tranceY, W - 28, tranceH, 11);
    ctx.fillStyle = '#241b15';
    ctx.fill();
    ctx.strokeStyle = eng.tranceHitsLeft > 0 ? '#ffe066' : '#4f3c2d';
    ctx.lineWidth = 1;
    ctx.stroke();

    const tRatio = eng.tranceHitsLeft > 0 ? 1 : eng.tranceGauge / 100;
    if (tRatio > 0.01) {
      roundRect(ctx, 16, tranceY + 2, (W - 32) * tRatio, tranceH - 4, 9);
      const tg = ctx.createLinearGradient(16, tranceY, W - 16, tranceY);
      tg.addColorStop(0, '#c4891d');
      tg.addColorStop(1, '#fff08a');
      ctx.fillStyle = tg;
      ctx.fill();
    }
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillStyle = tRatio > 0.45 ? '#1c1208' : '#e6d3b8';
    ctx.font = 'bold 11px sans-serif';
    ctx.fillText(
      eng.tranceHitsLeft > 0
        ? '✦ 剑心入神激活：剩余 ' + eng.tranceHitsLeft + ' 锤绝对免碎 ✦'
        : '入神槽 ' + Math.round(eng.tranceGauge) + '%（连击黄金区蓄力，满槽免碎）',
      W / 2,
      tranceY + tranceH / 2
    );

    // 5. 节奏落锤条
    const gaugeY = tranceY + tranceH + 12;
    const gaugeH = 38;
    const trackX = 16;
    const trackW = W - 32;
    const zone = eng.getGoldenZone();

    roundRect(ctx, trackX, gaugeY, trackW, gaugeH, 10);
    ctx.fillStyle = '#1b1410';
    ctx.fill();
    ctx.strokeStyle = '#6e5238';
    ctx.lineWidth = 1.4;
    ctx.stroke();

    // 黄金区
    const gx = trackX + zone.start * trackW;
    const gw = (zone.end - zone.start) * trackW;
    ctx.fillStyle = 'rgba(245, 166, 35, 0.42)';
    ctx.fillRect(gx, gaugeY + 3, gw, gaugeH - 6);

    // 完美核心区
    const sx = trackX + zone.sweetStart * trackW;
    const sw = (zone.sweetEnd - zone.sweetStart) * trackW;
    ctx.fillStyle = 'rgba(255, 240, 145, 0.82)';
    ctx.fillRect(sx, gaugeY + 3, sw, gaugeH - 6);

    // 黄金区标签
    ctx.fillStyle = '#3b2408';
    ctx.font = 'bold 10px sans-serif';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText('黄金区', W / 2, gaugeY + gaugeH / 2);

    // 游标指针
    const needleX = trackX + eng.gaugePos * trackW;
    ctx.fillStyle = '#ffffff';
    ctx.shadowColor = '#ffe066';
    ctx.shadowBlur = 8;
    roundRect(ctx, needleX - 4, gaugeY - 3, 8, gaugeH + 6, 4);
    ctx.fill();
    ctx.shadowBlur = 0;

    // 6. 核心大按钮：鼓风升温 + 节奏落锤
    const btnY = gaugeY + gaugeH + 14;
    const btnH = 62;
    const gap = 12;
    const bellowsW = Math.round((W - 28 - gap) * 0.43);
    const hammerW = W - 28 - gap - bellowsW;

    // 鼓风按钮
    const bX = 14;
    roundRect(ctx, bX, btnY, bellowsW, btnH, 12);
    const bGrad = ctx.createLinearGradient(bX, btnY, bX, btnY + btnH);
    bGrad.addColorStop(0, '#c74d1e');
    bGrad.addColorStop(1, '#7d2810');
    ctx.fillStyle = bGrad;
    ctx.fill();
    ctx.strokeStyle = '#ff9852';
    ctx.lineWidth = 1.4;
    ctx.stroke();
    ctx.fillStyle = '#fff5e6';
    ctx.font = 'bold 16px sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText('鼓风升温', bX + bellowsW / 2, btnY + 23);
    const heatGain = 14 + eng.getUpgradeLevel('bellowsPower') * 3 + (eng.hasRelic('dragon_bellows') ? 8 : 0);
    ctx.fillStyle = '#ffd5b3';
    ctx.font = '11px sans-serif';
    ctx.fillText('炉温 +' + heatGain + '°C', bX + bellowsW / 2, btnY + 45);
    this.addHit('btn_bellows', bX, btnY, bellowsW, btnH, 'bellows');

    // 落锤按钮
    const hX = bX + bellowsW + gap;
    roundRect(ctx, hX, btnY, hammerW, btnH, 12);
    const hGrad = ctx.createLinearGradient(hX, btnY, hX, btnY + btnH);
    if (eng.tranceHitsLeft > 0) {
      hGrad.addColorStop(0, '#f5c842');
      hGrad.addColorStop(1, '#b87c14');
    } else {
      hGrad.addColorStop(0, '#d9982e');
      hGrad.addColorStop(1, '#8c5315');
    }
    ctx.fillStyle = hGrad;
    ctx.fill();
    ctx.strokeStyle = '#ffe58f';
    ctx.lineWidth = 1.6;
    ctx.stroke();
    ctx.fillStyle = '#1f1205';
    ctx.font = 'bold 18px sans-serif';
    ctx.fillText('节奏落锤', hX + hammerW / 2, btnY + 23);
    ctx.fillStyle = '#3b240b';
    ctx.font = 'bold 11px sans-serif';
    ctx.fillText(odds.canForge ? '升阶 → ' + SWORDS[odds.nextTier].name : '已达神兵巅峰', hX + hammerW / 2, btnY + 45);
    this.addHit('btn_hammer', hX, btnY, hammerW, btnH, 'hammer');

    // 7. 次级按钮行：收剑售卖 + 快捷委托/试剑
    const subY = btnY + btnH + 10;
    const subH = 42;
    const sellW = Math.round((W - 28 - gap) * 0.58);
    const quickW = W - 28 - gap - sellW;

    const canSell = eng.swordTier >= 1;
    roundRect(ctx, 14, subY, sellW, subH, 10);
    ctx.fillStyle = canSell ? '#234a39' : '#251e18';
    ctx.fill();
    ctx.strokeStyle = canSell ? '#5ad1a4' : '#42352b';
    ctx.lineWidth = 1.2;
    ctx.stroke();
    ctx.fillStyle = canSell ? '#d9ffef' : '#78695c';
    ctx.font = 'bold 14px sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText(canSell ? '收剑售卖 +' + this._fmtNum(odds.currentPrice) + ' 两' : '收剑售卖（需 ≥1 阶）', 14 + sellW / 2, subY + subH / 2);
    if (canSell) {
      this.addHit('btn_sell', 14, subY, sellW, subH, 'sell');
    }

    const readyOrder = eng.commissions.find((c) => eng.swordTier >= c.reqTier);
    const qX = 14 + sellW + gap;
    roundRect(ctx, qX, subY, quickW, subH, 10);
    ctx.fillStyle = readyOrder ? '#3d3018' : '#28211b';
    ctx.fill();
    ctx.strokeStyle = readyOrder ? '#f5c451' : '#574637';
    ctx.lineWidth = 1.2;
    ctx.stroke();
    ctx.fillStyle = readyOrder ? '#ffe799' : '#d4c3b0';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText(readyOrder ? '可交付委托！' : '去试剑台', qX + quickW / 2, subY + subH / 2);
    this.addHit('btn_quick', qX, subY, quickW, subH, readyOrder ? 'switchTab' : 'openTrial', readyOrder ? 'orders' : null);
  }

  // ---- 江湖委托页 ----
  _drawOrdersTab(ctx, W, topY, H) {
    const eng = this.engine;
    const curSword = SWORDS[eng.swordTier];

    // 顶部手持提示
    roundRect(ctx, 14, topY + 4, W - 28, 46, 10);
    ctx.fillStyle = 'rgba(34, 25, 19, 0.94)';
    ctx.fill();
    ctx.strokeStyle = '#5c4633';
    ctx.lineWidth = 1;
    ctx.stroke();

    ctx.textAlign = 'left';
    ctx.textBaseline = 'middle';
    ctx.fillStyle = '#b5a28c';
    ctx.font = '12px sans-serif';
    ctx.fillText('当前炉中剑胚：', 26, topY + 27);
    ctx.fillStyle = curSword.rarityColor;
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText(curSword.name + '（第 ' + curSword.tier + ' 阶）', 118, topY + 27);

    // 3 张委托卡片
    let cy = topY + 62;
    const cardH = 122;
    for (let i = 0; i < eng.commissions.length; i++) {
      const ord = eng.commissions[i];
      const reqSword = SWORDS[ord.reqTier];
      const ready = eng.swordTier >= ord.reqTier;
      const rewardGold = Math.round(ord.rewardGold * eng.getGoldMultiplier());

      roundRect(ctx, 14, cy, W - 28, cardH, 12);
      ctx.fillStyle = ready ? 'rgba(32, 48, 38, 0.92)' : 'rgba(31, 23, 18, 0.92)';
      ctx.fill();
      ctx.strokeStyle = ready ? '#5ad1a4' : '#523e2e';
      ctx.lineWidth = ready ? 1.5 : 1;
      ctx.stroke();

      // 委托人标签
      roundRect(ctx, 26, cy + 12, 104, 20, 6);
      ctx.fillStyle = '#3b2b1f';
      ctx.fill();
      ctx.fillStyle = '#e8c48e';
      ctx.font = 'bold 11px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText(ord.client, 78, cy + 22);

      // 标题
      ctx.textAlign = 'left';
      ctx.fillStyle = '#fff5e4';
      ctx.font = 'bold 15px sans-serif';
      ctx.fillText(ord.title, 26, cy + 52);

      // 要求与赏金
      ctx.fillStyle = '#b09d87';
      ctx.font = '12px sans-serif';
      ctx.fillText('要求：≥ 第 ' + ord.reqTier + ' 阶（' + reqSword.name + '）', 26, cy + 76);

      ctx.fillStyle = '#ffd666';
      ctx.font = 'bold 13px sans-serif';
      const rewardStr = '赏金：' + this._fmtNum(rewardGold) + ' 两' + (ord.rewardScale > 0 ? '  + 裂龙鳞 ×' + ord.rewardScale : '');
      ctx.fillText(rewardStr, 26, cy + 100);

      // 右侧交付按钮
      const bW = 92;
      const bH = 38;
      const bX = W - 26 - bW;
      const bY = cy + cardH - bH - 14;
      roundRect(ctx, bX, bY, bW, bH, 9);
      ctx.fillStyle = ready ? '#38b882' : '#332820';
      ctx.fill();
      ctx.fillStyle = ready ? '#0f1f17' : '#857566';
      ctx.font = 'bold 13px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText(ready ? '交付委托' : '阶位未达', bX + bW / 2, bY + bH / 2);
      if (ready) {
        this.addHit('deliver_' + ord.id, bX, bY, bW, bH, 'deliverCommission', ord.id);
      }

      cy += cardH + 12;
    }

    // 底部幽灵商人预告卡片
    const infoY = cy + 4;
    if (infoY + 68 < topY + H) {
      roundRect(ctx, 14, infoY, W - 28, 66, 12);
      ctx.fillStyle = 'rgba(42, 24, 54, 0.72)';
      ctx.fill();
      ctx.strokeStyle = '#7e4ea8';
      ctx.lineWidth = 1;
      ctx.stroke();

      ctx.textAlign = 'left';
      ctx.fillStyle = '#e5c4ff';
      ctx.font = 'bold 13px sans-serif';
      ctx.fillText('幽灵商人行踪', 26, infoY + 22);
      ctx.fillStyle = '#bfa6d4';
      ctx.font = '11px sans-serif';
      const nextGhost = eng.isGhostMerchantHere() ? '今日已在铺外候驾！点击右上或此处进入' : '每逢第 3、6、9… 日现身，出售特惠裂龙鳞与稀有遗物';
      ctx.fillText(nextGhost, 26, infoY + 44);
      if (eng.isGhostMerchantHere()) {
        this.addHit('ghost_from_orders', 14, infoY, W - 28, 66, 'openGhost');
      }
    }
  }

  // ---- 锻造精通 & 遗物架 ----
  _drawMasteryTab(ctx, W, topY, H) {
    const eng = this.engine;

    // 子页签切换条
    const tabY = topY + 4;
    const tabW = (W - 36) / 2;
    const subTabs = [
      { id: 'upgrades', label: '锻造精通（永久升级）' },
      { id: 'relics', label: '遗物架（' + eng.relics.length + '/' + RELICS.length + '）' }
    ];
    for (let i = 0; i < 2; i++) {
      const tx = 14 + i * (tabW + 8);
      const active = eng.masterySubTab === subTabs[i].id;
      roundRect(ctx, tx, tabY, tabW, 34, 9);
      ctx.fillStyle = active ? '#d49532' : '#261d17';
      ctx.fill();
      ctx.strokeStyle = active ? '#ffe28a' : '#4d3b2c';
      ctx.lineWidth = 1;
      ctx.stroke();
      ctx.fillStyle = active ? '#1b1106' : '#baa894';
      ctx.font = 'bold 12px sans-serif';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(subTabs[i].label, tx + tabW / 2, tabY + 17);
      this.addHit('sub_' + subTabs[i].id, tx, tabY, tabW, 34, 'setMasterySub', subTabs[i].id);
    }

    const listY = tabY + 44;
    const availH = H - 52;

    if (eng.masterySubTab === 'upgrades') {
      const cardH = Math.min(82, Math.floor((availH - 5 * 8) / UPGRADES.length));
      for (let i = 0; i < UPGRADES.length; i++) {
        const upg = UPGRADES[i];
        const lv = eng.getUpgradeLevel(upg.id);
        const maxed = lv >= upg.maxLevel;
        const cost = maxed ? 0 : getUpgradeCost(upg, lv);
        const canBuy = !maxed && eng.gold >= cost;
        const cy = listY + i * (cardH + 8);

        roundRect(ctx, 14, cy, W - 28, cardH, 10);
        ctx.fillStyle = 'rgba(32, 24, 18, 0.94)';
        ctx.fill();
        ctx.strokeStyle = canBuy ? '#b8893c' : '#473628';
        ctx.lineWidth = 1;
        ctx.stroke();

        // 印章图标
        roundRect(ctx, 24, cy + (cardH - 42) / 2, 42, 42, 8);
        ctx.fillStyle = '#3d2a1c';
        ctx.fill();
        ctx.strokeStyle = '#c49145';
        ctx.lineWidth = 1.2;
        ctx.stroke();
        ctx.fillStyle = '#ffd780';
        ctx.font = 'bold 18px sans-serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText(upg.icon, 45, cy + cardH / 2);

        // 名称与说明
        ctx.textAlign = 'left';
        ctx.fillStyle = '#fff5e4';
        ctx.font = 'bold 14px sans-serif';
        ctx.fillText(upg.name + '  Lv.' + lv + '/' + upg.maxLevel, 76, cy + cardH * 0.34);
        ctx.fillStyle = '#b09d87';
        ctx.font = '11px sans-serif';
        ctx.fillText(upg.desc, 76, cy + cardH * 0.68);

        // 升级按钮
        const bW = 78;
        const bH = 34;
        const bX = W - 24 - bW;
        const bY = cy + (cardH - bH) / 2;
        roundRect(ctx, bX, bY, bW, bH, 8);
        ctx.fillStyle = maxed ? '#2d2620' : canBuy ? '#d9992b' : '#33271e';
        ctx.fill();
        ctx.fillStyle = maxed ? '#877869' : canBuy ? '#1c1205' : '#857464';
        ctx.font = 'bold 12px sans-serif';
        ctx.textAlign = 'center';
        ctx.fillText(maxed ? '已满级' : this._fmtNum(cost) + ' 两', bX + bW / 2, bY + bH / 2);
        if (!maxed) {
          this.addHit('upg_' + upg.id, bX, bY, bW, bH, 'buyUpgrade', upg.id);
        }
      }
    } else {
      // 遗物架 2×4 网格
      const gap = 10;
      const cellW = (W - 28 - gap) / 2;
      const cellH = Math.min(118, Math.floor((availH - 3 * gap) / 4));
      for (let i = 0; i < RELICS.length; i++) {
        const rel = RELICS[i];
        const owned = eng.hasRelic(rel.id);
        const col = i % 2;
        const row = Math.floor(i / 2);
        const rx = 14 + col * (cellW + gap);
        const ry = listY + row * (cellH + gap);

        roundRect(ctx, rx, ry, cellW, cellH, 10);
        ctx.fillStyle = owned ? 'rgba(42, 31, 22, 0.96)' : 'rgba(24, 19, 16, 0.85)';
        ctx.fill();
        ctx.strokeStyle = owned ? rel.color : '#3d3026';
        ctx.lineWidth = owned ? 1.5 : 1;
        ctx.stroke();

        // 稀有度徽章
        roundRect(ctx, rx + 10, ry + 10, 22, 22, 5);
        ctx.fillStyle = owned ? rel.color : '#3b332c';
        ctx.fill();
        ctx.fillStyle = owned ? '#181008' : '#7a6d60';
        ctx.font = 'bold 11px sans-serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText(rel.rarity, rx + 21, ry + 21);

        ctx.textAlign = 'left';
        ctx.fillStyle = owned ? '#fff5e4' : '#7d7064';
        ctx.font = 'bold 13px sans-serif';
        ctx.fillText(rel.name, rx + 38, ry + 21);

        ctx.fillStyle = owned ? '#cfc0ad' : '#695e54';
        ctx.font = '10px sans-serif';
        wrapText(ctx, rel.desc, rx + 10, ry + 48, cellW - 20, 15);

        ctx.fillStyle = owned ? '#6ee7a8' : '#9c7eb8';
        ctx.font = 'bold 10px sans-serif';
        ctx.fillText(owned ? '● 已供奉生效' : '幽灵商人处获取', rx + 10, ry + cellH - 14);
      }
    }
  }

  // ---- 十二名剑 · 剑冢图鉴 ----
  _drawCodexTab(ctx, W, topY, H) {
    const eng = this.engine;
    const unlocked = eng.getUnlockedCodexCount();

    roundRect(ctx, 14, topY + 4, W - 28, 38, 10);
    ctx.fillStyle = 'rgba(34, 25, 19, 0.92)';
    ctx.fill();
    ctx.strokeStyle = '#5c4633';
    ctx.lineWidth = 1;
    ctx.stroke();

    ctx.textAlign = 'left';
    ctx.textBaseline = 'middle';
    ctx.fillStyle = '#f5e6cc';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText('剑冢十二名剑图鉴', 26, topY + 23);
    ctx.textAlign = 'right';
    ctx.fillStyle = '#ffd666';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText('已收录 ' + unlocked + ' / 12', W - 26, topY + 23);

    const gridTop = topY + 50;
    const gap = 8;
    const cols = 3;
    const rows = 4;
    const cellW = (W - 28 - gap * (cols - 1)) / cols;
    const cellH = Math.min(126, Math.floor((H - 58 - gap * (rows - 1)) / rows));

    for (let t = 1; t <= 12; t++) {
      const idx = t - 1;
      const col = idx % cols;
      const row = Math.floor(idx / cols);
      const cx = 14 + col * (cellW + gap);
      const cy = gridTop + row * (cellH + gap);
      const sword = SWORDS[t];
      const rec = eng.codex[t];

      roundRect(ctx, cx, cy, cellW, cellH, 10);
      ctx.fillStyle = rec ? 'rgba(36, 27, 21, 0.96)' : 'rgba(22, 18, 15, 0.88)';
      ctx.fill();
      ctx.strokeStyle = rec ? sword.rarityColor : '#382c23';
      ctx.lineWidth = rec ? 1.4 : 1;
      ctx.stroke();

      // 阶位标
      ctx.textAlign = 'left';
      ctx.textBaseline = 'middle';
      ctx.fillStyle = rec ? sword.rarityColor : '#665b50';
      ctx.font = 'bold 10px sans-serif';
      ctx.fillText(t + '阶', cx + 8, cy + 14);

      if (rec) {
        ctx.textAlign = 'right';
        ctx.fillStyle = '#a89680';
        ctx.fillText('×' + rec.count, cx + cellW - 8, cy + 14);

        // 迷你名剑缩略图
        this.drawSword(ctx, cx + cellW / 2, cy + cellH * 0.48, sword, 20, 0.36, { horizontal: true });

        ctx.textAlign = 'center';
        ctx.fillStyle = '#fff3dc';
        ctx.font = 'bold 12px sans-serif';
        ctx.fillText(sword.name, cx + cellW / 2, cy + cellH - 22);
        ctx.fillStyle = '#9e8b76';
        ctx.font = '10px sans-serif';
        ctx.fillText(sword.title, cx + cellW / 2, cy + cellH - 9);

        this.addHit('codex_' + t, cx, cy, cellW, cellH, 'openCodexDetail', t);
      } else {
        // 未解锁剪影
        ctx.textAlign = 'center';
        ctx.fillStyle = '#4a3f36';
        ctx.font = 'bold 20px sans-serif';
        ctx.fillText('？', cx + cellW / 2, cy + cellH * 0.48);
        ctx.fillStyle = '#6b5e53';
        ctx.font = '11px sans-serif';
        ctx.fillText('未铸成', cx + cellW / 2, cy + cellH - 16);
      }
    }
  }

  // ---- 试剑台 ----
  _drawTrialTab(ctx, W, topY, H) {
    const eng = this.engine;
    const trial = eng.trial;
    const sword = SWORDS[trial.selectedTier] || SWORDS[1];

    // 顶部选剑条
    const barY = topY + 4;
    roundRect(ctx, 14, barY, W - 28, 44, 10);
    ctx.fillStyle = 'rgba(34, 25, 19, 0.94)';
    ctx.fill();
    ctx.strokeStyle = sword.rarityColor;
    ctx.lineWidth = 1.2;
    ctx.stroke();

    // 左切换
    roundRect(ctx, 20, barY + 7, 36, 30, 7);
    ctx.fillStyle = '#382a20';
    ctx.fill();
    ctx.fillStyle = '#f5e6cc';
    ctx.font = 'bold 16px sans-serif';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText('‹', 38, barY + 22);
    this.addHit('trial_prev', 18, barY + 4, 42, 36, 'trialSwitch', -1);

    // 右切换
    roundRect(ctx, W - 56, barY + 7, 36, 30, 7);
    ctx.fillStyle = '#382a20';
    ctx.fill();
    ctx.fillStyle = '#f5e6cc';
    ctx.fillText('›', W - 38, barY + 22);
    this.addHit('trial_next', W - 60, barY + 4, 42, 36, 'trialSwitch', 1);

    ctx.fillStyle = '#fff5e4';
    ctx.font = 'bold 15px sans-serif';
    ctx.fillText(sword.name + ' · 试剑台', W / 2, barY + 16);
    ctx.fillStyle = '#b09d87';
    ctx.font = '11px sans-serif';
    ctx.fillText('斩击积分 ' + trial.score + '  |  连斩 ×' + trial.combo, W / 2, barY + 33);

    // 试剑演武场画布
    const arenaY = barY + 52;
    const arenaH = H - 62;
    roundRect(ctx, 14, arenaY, W - 28, arenaH, 14);
    ctx.save();
    ctx.clip();

    const aGrad = ctx.createLinearGradient(0, arenaY, 0, arenaY + arenaH);
    aGrad.addColorStop(0, '#131b1c');
    aGrad.addColorStop(0.65, '#1b2624');
    aGrad.addColorStop(1, '#141715');
    ctx.fillStyle = aGrad;
    ctx.fillRect(14, arenaY, W - 28, arenaH);

    // 远景冷月与竹影
    ctx.fillStyle = 'rgba(230, 245, 240, 0.12)';
    ctx.beginPath();
    ctx.arc(W - 82, arenaY + 66, 34, 0, Math.PI * 2);
    ctx.fill();

    // 靶标绘制
    for (let i = 0; i < trial.targets.length; i++) {
      const t = trial.targets[i];
      ctx.save();
      ctx.translate(t.x, t.y);
      ctx.scale(t.scale, t.scale);
      ctx.rotate(Math.sin(t.swayPhase) * 0.04);
      this._drawTrialTargetShape(ctx, t.kind, t.w, t.h);
      ctx.restore();
    }

    // 斩断飞出的两半
    for (let i = 0; i < trial.halves.length; i++) {
      const h = trial.halves[i];
      ctx.save();
      ctx.globalAlpha = Math.max(0, h.life / 0.85);
      ctx.translate(h.x, h.y);
      ctx.rotate(h.rot);
      this._drawTrialTargetShape(ctx, h.kind, h.w, h.h);
      ctx.restore();
    }

    // 剑气斩痕
    for (let i = 0; i < trial.trails.length; i++) {
      const tr = trial.trails[i];
      const alpha = Math.max(0, tr.life / tr.maxLife);
      ctx.save();
      ctx.globalAlpha = alpha;
      ctx.strokeStyle = tr.color;
      ctx.lineWidth = 6 * alpha + 2;
      ctx.lineCap = 'round';
      ctx.shadowColor = tr.color;
      ctx.shadowBlur = 14;
      ctx.beginPath();
      ctx.moveTo(tr.x1, tr.y1);
      ctx.lineTo(tr.x2, tr.y2);
      ctx.stroke();

      ctx.strokeStyle = '#ffffff';
      ctx.lineWidth = 2 * alpha + 1;
      ctx.beginPath();
      ctx.moveTo(tr.x1, tr.y1);
      ctx.lineTo(tr.x2, tr.y2);
      ctx.stroke();
      ctx.restore();
    }

    // 底部展示当前所执名剑与操作提示
    this.drawSword(ctx, W / 2, arenaY + arenaH - 58, sword, 15, 0.82, { horizontal: true });
    ctx.textAlign = 'center';
    ctx.fillStyle = 'rgba(220, 238, 232, 0.78)';
    ctx.font = '12px sans-serif';
    ctx.fillText('在演武场滑动或点按，挥剑斩断青竹与草人！', W / 2, arenaY + arenaH - 18);

    ctx.restore();
    roundRect(ctx, 14, arenaY, W - 28, arenaH, 14);
    ctx.strokeStyle = '#3b524d';
    ctx.lineWidth = 1.2;
    ctx.stroke();

    this.addHit('trial_arena', 14, arenaY, W - 28, arenaH, 'trialArena');
  }

  _drawTrialTargetShape(ctx, kind, w, h) {
    if (kind === 'bamboo') {
      roundRect(ctx, -w / 2, -h / 2, w, h, 6);
      ctx.fillStyle = '#3d8f5a';
      ctx.fill();
      ctx.strokeStyle = '#8ef0ab';
      ctx.lineWidth = 1.2;
      ctx.stroke();
      ctx.strokeStyle = '#255c38';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.moveTo(-w / 2, -h * 0.16);
      ctx.lineTo(w / 2, -h * 0.16);
      ctx.moveTo(-w / 2, h * 0.18);
      ctx.lineTo(w / 2, h * 0.18);
      ctx.stroke();
    } else if (kind === 'straw') {
      roundRect(ctx, -w / 2, -h / 2, w, h, 10);
      ctx.fillStyle = '#c49b52';
      ctx.fill();
      ctx.strokeStyle = '#ffe099';
      ctx.lineWidth = 1.2;
      ctx.stroke();
      ctx.fillStyle = '#7a5824';
      ctx.fillRect(-w / 2, -6, w, 12);
    } else {
      roundRect(ctx, -w / 2, -h / 2, w, h, 6);
      ctx.fillStyle = '#5c4033';
      ctx.fill();
      ctx.strokeStyle = '#b0846a';
      ctx.lineWidth = 1.4;
      ctx.stroke();
    }
  }

  // ---- 程序化宝剑渲染（核心美学） ----
  drawSword(ctx, cx, cy, sword, temp, scale, opts) {
    const o = opts || {};
    const b = sword.blade;
    const heat = Math.max(0, Math.min(1, (temp - 20) / 80));
    const tempInfo = getTempColor(temp);

    ctx.save();
    ctx.translate(cx, cy);
    ctx.scale(scale, scale);
    if (!o.horizontal) {
      ctx.rotate(-Math.PI / 2);
    }

    const totalLen = b.length;
    const halfW = b.width / 2;
    const hiltLen = 42;
    const startX = -totalLen * 0.42;
    const bladeStartX = startX + hiltLen;
    const tipX = bladeStartX + (totalLen - hiltLen);

    // 剑气外发光
    ctx.save();
    ctx.shadowColor = heat > 0.35 ? tempInfo.hex : b.glow;
    ctx.shadowBlur = o.inTrance ? 28 : 10 + heat * 18;

    // 剑刃主体（双锋直剑）
    ctx.beginPath();
    ctx.moveTo(bladeStartX, -halfW);
    ctx.lineTo(tipX - 24, -halfW * (1 - b.taper * 0.55));
    ctx.lineTo(tipX, 0);
    ctx.lineTo(tipX - 24, halfW * (1 - b.taper * 0.55));
    ctx.lineTo(bladeStartX, halfW);
    ctx.closePath();

    const bladeGrad = ctx.createLinearGradient(bladeStartX, -halfW, bladeStartX, halfW);
    bladeGrad.addColorStop(0, b.edge);
    bladeGrad.addColorStop(0.5, b.primary);
    bladeGrad.addColorStop(1, b.edge);
    ctx.fillStyle = bladeGrad;
    ctx.fill();

    // 炉温灼热叠加层
    if (heat > 0.08) {
      ctx.globalAlpha = heat * 0.68;
      const heatGrad = ctx.createLinearGradient(bladeStartX, 0, tipX, 0);
      heatGrad.addColorStop(0, tempInfo.hex);
      heatGrad.addColorStop(1, temp > 80 ? '#ffffff' : tempInfo.hex);
      ctx.fillStyle = heatGrad;
      ctx.fill();
      ctx.globalAlpha = 1;
    }

    // 干将莫邪双魂流光 / 轩辕星辰纹
    if (b.dualAura) {
      ctx.strokeStyle = b.dualAura;
      ctx.lineWidth = 1.6;
      ctx.stroke();
    } else if (b.imperial) {
      ctx.strokeStyle = '#fff5b8';
      ctx.lineWidth = 1.8;
      ctx.stroke();
    }
    ctx.restore();

    // 剑脊与血槽
    if (b.fuller) {
      ctx.strokeStyle = 'rgba(255, 255, 255, 0.55)';
      ctx.lineWidth = 1.2;
      ctx.beginPath();
      ctx.moveTo(bladeStartX + 4, 0);
      ctx.lineTo(tipX - 18, 0);
      ctx.stroke();
    }

    // 剑柄与剑首
    if (b.guard !== 'none') {
      roundRect(ctx, startX, -4.5, hiltLen, 9, 4);
      ctx.fillStyle = '#3d281c';
      ctx.fill();
      ctx.strokeStyle = b.accent;
      ctx.lineWidth = 1;
      ctx.stroke();

      // 剑首（圆珠）
      ctx.beginPath();
      ctx.arc(startX - 2, 0, 6.5, 0, Math.PI * 2);
      ctx.fillStyle = b.accent;
      ctx.fill();

      // 剑格（护手）
      ctx.fillStyle = b.accent;
      if (b.guard === 'dragon' || b.guard === 'imperial' || b.guard === 'wing') {
        ctx.beginPath();
        ctx.moveTo(bladeStartX - 6, 0);
        ctx.lineTo(bladeStartX + 4, -halfW - 11);
        ctx.lineTo(bladeStartX + 9, -halfW - 4);
        ctx.lineTo(bladeStartX + 5, 0);
        ctx.lineTo(bladeStartX + 9, halfW + 4);
        ctx.lineTo(bladeStartX + 4, halfW + 11);
        ctx.closePath();
        ctx.fill();
      } else {
        roundRect(ctx, bladeStartX - 4, -halfW - 7, 8, (halfW + 7) * 2, 3);
        ctx.fill();
      }
    }

    ctx.restore();
  }

  // ---- 粒子与飘字 ----
  _drawParticlesAndTexts(ctx) {
    const eng = this.engine;
    for (let i = 0; i < eng.particles.length; i++) {
      const p = eng.particles[i];
      ctx.save();
      ctx.globalAlpha = Math.max(0, p.life / p.maxLife);
      ctx.fillStyle = p.color;
      ctx.beginPath();
      ctx.arc(p.x, p.y, p.size, 0, Math.PI * 2);
      ctx.fill();
      ctx.restore();
    }

    for (let i = 0; i < eng.floatingTexts.length; i++) {
      const ft = eng.floatingTexts[i];
      ctx.save();
      ctx.globalAlpha = Math.max(0, ft.life / ft.maxLife);
      ctx.font = 'bold ' + ft.size + 'px sans-serif';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.strokeStyle = 'rgba(0, 0, 0, 0.85)';
      ctx.lineWidth = 3;
      ctx.strokeText(ft.text, ft.x, ft.y);
      ctx.fillStyle = ft.color;
      ctx.fillText(ft.text, ft.x, ft.y);
      ctx.restore();
    }
  }

  // ---- 底部导航栏 ----
  _drawBottomNav(ctx, W, y, h) {
    const eng = this.engine;
    ctx.fillStyle = '#17110d';
    ctx.fillRect(0, y, W, h + 36);
    ctx.strokeStyle = '#3d2e22';
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.moveTo(0, y);
    ctx.lineTo(W, y);
    ctx.stroke();

    const tabs = [
      { id: 'forge', label: '打铁', icon: '锤' },
      { id: 'orders', label: '委托', icon: '令', dot: eng.commissions.some((c) => eng.swordTier >= c.reqTier) },
      { id: 'mastery', label: '精通', icon: '秘' },
      { id: 'codex', label: '剑冢', icon: '鉴' },
      { id: 'trial', label: '试剑', icon: '斩' }
    ];
    const tabW = W / tabs.length;

    for (let i = 0; i < tabs.length; i++) {
      const t = tabs[i];
      const tx = i * tabW;
      const active = eng.activeTab === t.id;

      if (active) {
        roundRect(ctx, tx + 6, y + 6, tabW - 12, h - 12, 10);
        ctx.fillStyle = 'rgba(217, 152, 46, 0.22)';
        ctx.fill();
        ctx.strokeStyle = '#e0a943';
        ctx.lineWidth = 1.2;
        ctx.stroke();
      }

      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillStyle = active ? '#ffd875' : '#8f7d6b';
      ctx.font = 'bold 15px sans-serif';
      ctx.fillText(t.icon, tx + tabW / 2, y + 22);
      ctx.font = active ? 'bold 11px sans-serif' : '11px sans-serif';
      ctx.fillText(t.label, tx + tabW / 2, y + 43);

      if (t.dot) {
        ctx.fillStyle = '#5ad1a4';
        ctx.beginPath();
        ctx.arc(tx + tabW / 2 + 16, y + 14, 4, 0, Math.PI * 2);
        ctx.fill();
      }

      this.addHit('nav_' + t.id, tx, y, tabW, h, 'switchTab', t.id);
    }
  }

  // ---- 弹窗：碎剑挽回 ----
  _drawRescueModal(ctx, W, H) {
    const eng = this.engine;
    const r = eng.pendingRescue;
    this._drawBackdrop(ctx, W, H);

    const mW = 326;
    const mH = 310;
    const mX = (W - mW) / 2;
    const mY = (H - mH) / 2;
    roundRect(ctx, mX, mY, mW, mH, 16);
    ctx.fillStyle = '#211613';
    ctx.fill();
    ctx.strokeStyle = '#ff6b57';
    ctx.lineWidth = 1.8;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillStyle = '#ff7866';
    ctx.font = 'bold 20px sans-serif';
    ctx.fillText('剑胚濒临碎裂！', W / 2, mY + 34);

    ctx.fillStyle = '#f0dec6';
    ctx.font = '13px sans-serif';
    ctx.fillText('「' + r.swordName + '」（第 ' + r.tier + ' 阶）火候失衡', W / 2, mY + 66);
    ctx.fillStyle = '#b09d87';
    ctx.font = '12px sans-serif';
    ctx.fillText('立即挽回可保留当前阶位，不损分毫', W / 2, mY + 88);

    // 选项 1：使用裂龙鳞
    const b1Y = mY + 114;
    const hasScale = eng.scales >= 1;
    roundRect(ctx, mX + 20, b1Y, mW - 40, 48, 10);
    ctx.fillStyle = hasScale ? '#1e5761' : '#2d2420';
    ctx.fill();
    ctx.strokeStyle = hasScale ? '#68edf5' : '#4f4038';
    ctx.lineWidth = 1.4;
    ctx.stroke();
    ctx.fillStyle = hasScale ? '#e8ffff' : '#807065';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText('裂龙鳞护剑（持有 ' + eng.scales + ' 枚）', W / 2, b1Y + 24);
    this.addHit('rescue_scale', mX + 20, b1Y, mW - 40, 48, 'rescueScale');

    // 选项 2：IAA 激励视频挽回
    const b2Y = b1Y + 60;
    roundRect(ctx, mX + 20, b2Y, mW - 40, 48, 10);
    ctx.fillStyle = '#c4851d';
    ctx.fill();
    ctx.strokeStyle = '#ffe58f';
    ctx.lineWidth = 1.4;
    ctx.stroke();
    ctx.fillStyle = '#1f1205';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText('观看激励视频 · 神火重铸挽回', W / 2, b2Y + 24);
    this.addHit('rescue_ad', mX + 20, b2Y, mW - 40, 48, 'rescueAd');

    // 选项 3：接受碎裂
    const b3Y = b2Y + 62;
    roundRect(ctx, mX + 46, b3Y, mW - 92, 38, 9);
    ctx.fillStyle = '#332420';
    ctx.fill();
    ctx.fillStyle = '#b8a08e';
    ctx.font = '12px sans-serif';
    ctx.fillText('忍痛放弃（回收碎铁 +' + r.scrapGold + ' 两）', W / 2, b3Y + 19);
    this.addHit('rescue_accept', mX + 46, b3Y, mW - 92, 38, 'acceptShatter');
  }

  // ---- 弹窗：2秒模拟激励视频（浏览器预览） ----
  _drawAdSimModal(ctx, W, H) {
    const ad = this.engine.adSim;
    this._drawBackdrop(ctx, W, H);

    const mW = 300;
    const mH = 180;
    const mX = (W - mW) / 2;
    const mY = (H - mH) / 2;
    roundRect(ctx, mX, mY, mW, mH, 14);
    ctx.fillStyle = '#161b22';
    ctx.fill();
    ctx.strokeStyle = '#ffd666';
    ctx.lineWidth = 1.5;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillStyle = '#ffd666';
    ctx.font = 'bold 16px sans-serif';
    ctx.fillText('激励视频播放中（预览模拟）', W / 2, mY + 40);

    ctx.fillStyle = '#d4dee8';
    ctx.font = '13px sans-serif';
    ctx.fillText('微信端将自动调用 wx.createRewardedVideoAd', W / 2, mY + 74);

    const sec = Math.max(1, Math.ceil(ad.remaining));
    ctx.fillStyle = '#6ee7a8';
    ctx.font = 'bold 26px sans-serif';
    ctx.fillText(sec + ' 秒后发放挽回奖励', W / 2, mY + 124);
  }

  // ---- 弹窗：每日纳贡结算 ----
  _drawDaySummaryModal(ctx, W, H) {
    const s = this.engine.daySummary;
    this._drawBackdrop(ctx, W, H);

    const mW = 320;
    const mH = 266;
    const mX = (W - mW) / 2;
    const mY = (H - mH) / 2;
    roundRect(ctx, mX, mY, mW, mH, 16);
    ctx.fillStyle = '#211812';
    ctx.fill();
    ctx.strokeStyle = '#f5c451';
    ctx.lineWidth = 1.8;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillStyle = '#ffe07d';
    ctx.font = 'bold 20px sans-serif';
    ctx.fillText('第 ' + s.day + ' 日 · 纳贡达成！', W / 2, mY + 36);

    ctx.fillStyle = '#e8d6be';
    ctx.font = '13px sans-serif';
    ctx.fillText('今日营收：' + this._fmtNum(s.earned) + ' 两（目标 ' + this._fmtNum(s.tribute) + ' 两）', W / 2, mY + 76);
    ctx.fillStyle = '#6ee7a8';
    ctx.font = 'bold 14px sans-serif';
    ctx.fillText('纳贡嘉奖：+' + this._fmtNum(s.bonusGold) + ' 两  + 裂龙鳞 ×' + s.bonusScale, W / 2, mY + 108);

    if (s.nextIsGhostDay) {
      roundRect(ctx, mX + 24, mY + 132, mW - 48, 42, 8);
      ctx.fillStyle = 'rgba(84, 38, 120, 0.55)';
      ctx.fill();
      ctx.strokeStyle = '#c084fc';
      ctx.lineWidth = 1;
      ctx.stroke();
      ctx.fillStyle = '#ecd4ff';
      ctx.font = 'bold 13px sans-serif';
      ctx.fillText('✦ 第 ' + s.nextDay + ' 日：幽灵商人已携奇珍来访！', W / 2, mY + 153);
    }

    const bY = mY + mH - 64;
    roundRect(ctx, mX + 36, bY, mW - 72, 44, 10);
    ctx.fillStyle = '#d9982e';
    ctx.fill();
    ctx.fillStyle = '#1c1205';
    ctx.font = 'bold 15px sans-serif';
    ctx.fillText(s.nextIsGhostDay ? '迎接幽灵商人' : '开启第 ' + s.nextDay + ' 日', W / 2, bY + 22);
    this.addHit('close_day_summary', mX + 36, bY, mW - 72, 44, 'closeDaySummary');
  }

  // ---- 弹窗：幽灵商人 ----
  _drawGhostShopModal(ctx, W, H) {
    const shop = this.engine.ghostShop;
    this._drawBackdrop(ctx, W, H);

    const mW = 340;
    const mH = 420;
    const mX = (W - mW) / 2;
    const mY = (H - mH) / 2;
    roundRect(ctx, mX, mY, mW, mH, 16);
    ctx.fillStyle = '#1a1224';
    ctx.fill();
    ctx.strokeStyle = '#b97aff';
    ctx.lineWidth = 1.8;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillStyle = '#e6c8ff';
    ctx.font = 'bold 19px sans-serif';
    ctx.fillText('幽灵商人 · 鬼市奇珍', W / 2, mY + 32);
    ctx.fillStyle = '#a890bf';
    ctx.font = '11px sans-serif';
    ctx.fillText('每逢三日现身一次，持有银两：' + this._fmtNum(this.engine.gold) + ' 两', W / 2, mY + 56);

    let iy = mY + 76;
    for (let i = 0; i < shop.items.length; i++) {
      const it = shop.items[i];
      const canBuy = !it.sold && this.engine.gold >= it.price;
      roundRect(ctx, mX + 16, iy, mW - 32, 86, 10);
      ctx.fillStyle = 'rgba(38, 25, 54, 0.92)';
      ctx.fill();
      ctx.strokeStyle = it.sold ? '#3c304a' : '#7e52b3';
      ctx.lineWidth = 1.1;
      ctx.stroke();

      ctx.textAlign = 'left';
      ctx.fillStyle = it.rarityColor || '#f2e0ff';
      ctx.font = 'bold 14px sans-serif';
      ctx.fillText(it.name, mX + 28, iy + 24);

      ctx.fillStyle = '#b6a1cc';
      ctx.font = '11px sans-serif';
      wrapText(ctx, it.desc, mX + 28, iy + 48, mW - 140, 15);

      const bW = 78;
      const bH = 36;
      const bX = mX + mW - 26 - bW;
      const bY = iy + 25;
      roundRect(ctx, bX, bY, bW, bH, 8);
      ctx.fillStyle = it.sold ? '#2a2233' : canBuy ? '#9e5ce6' : '#3a2b4a';
      ctx.fill();
      ctx.fillStyle = it.sold ? '#756885' : canBuy ? '#ffffff' : '#8e7ba3';
      ctx.font = 'bold 12px sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText(it.sold ? '已售罄' : this._fmtNum(it.price) + ' 两', bX + bW / 2, bY + bH / 2);
      if (!it.sold) {
        this.addHit('ghost_buy_' + i, bX, bY, bW, bH, 'buyGhostItem', i);
      }

      iy += 96;
    }

    const closeY = mY + mH - 52;
    roundRect(ctx, mX + 70, closeY, mW - 140, 38, 10);
    ctx.fillStyle = '#332445';
    ctx.fill();
    ctx.fillStyle = '#d9c4ed';
    ctx.font = 'bold 13px sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText('暂离鬼市', W / 2, closeY + 19);
    this.addHit('ghost_close', mX + 70, closeY, mW - 140, 38, 'closeGhost');
  }

  // ---- 弹窗：图鉴名剑详情 ----
  _drawCodexModal(ctx, W, H, tier) {
    const sword = SWORDS[tier];
    const rec = this.engine.codex[tier];
    this._drawBackdrop(ctx, W, H);

    const mW = 324;
    const mH = 340;
    const mX = (W - mW) / 2;
    const mY = (H - mH) / 2;
    roundRect(ctx, mX, mY, mW, mH, 16);
    ctx.fillStyle = '#1f1713';
    ctx.fill();
    ctx.strokeStyle = sword.rarityColor;
    ctx.lineWidth = 1.8;
    ctx.stroke();

    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillStyle = sword.rarityColor;
    ctx.font = 'bold 20px sans-serif';
    ctx.fillText(sword.name + '（' + sword.rarity + '）', W / 2, mY + 34);
    ctx.fillStyle = '#b09d87';
    ctx.font = '12px sans-serif';
    ctx.fillText('第 ' + sword.tier + ' 阶 · ' + sword.title + ' · 已铸 ' + (rec ? rec.count : 0) + ' 柄', W / 2, mY + 58);

    // 大图展示
    this.drawSword(ctx, W / 2, mY + 128, sword, 35, 1.0, { horizontal: true });

    // 剑志
    ctx.textAlign = 'left';
    ctx.fillStyle = '#e6d6c0';
    ctx.font = '12px sans-serif';
    wrapText(ctx, sword.lore, mX + 24, mY + 190, mW - 48, 19);

    ctx.textAlign = 'center';
    ctx.fillStyle = '#ffd666';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText('基础估值：' + this._fmtNum(sword.basePrice) + ' 两', W / 2, mY + 252);

    // 按钮
    const bY = mY + mH - 60;
    roundRect(ctx, mX + 20, bY, 134, 40, 10);
    ctx.fillStyle = '#265445';
    ctx.fill();
    ctx.fillStyle = '#d4ffef';
    ctx.font = 'bold 13px sans-serif';
    ctx.fillText('前往试剑台', mX + 87, bY + 20);
    this.addHit('codex_trial', mX + 20, bY, 134, 40, 'enterTrialTier', tier);

    roundRect(ctx, mX + mW - 154, bY, 134, 40, 10);
    ctx.fillStyle = '#382a20';
    ctx.fill();
    ctx.fillStyle = '#e0cbb2';
    ctx.fillText('关闭', mX + mW - 87, bY + 20);
    this.addHit('codex_close', mX + mW - 154, bY, 134, 40, 'closeCodex');
  }

  _drawBackdrop(ctx, W, H) {
    ctx.fillStyle = 'rgba(0, 0, 0, 0.72)';
    ctx.fillRect(0, 0, W, H);
    // 阻断底层点击
    this.addHit('modal_blocker', 0, 0, W, H, 'noop');
  }

  _drawToast(ctx, W, y, text) {
    ctx.save();
    ctx.font = 'bold 12px sans-serif';
    const tw = Math.min(W - 40, ctx.measureText(text).width + 32);
    roundRect(ctx, (W - tw) / 2, y, tw, 32, 16);
    ctx.fillStyle = 'rgba(18, 13, 10, 0.92)';
    ctx.fill();
    ctx.strokeStyle = '#e0a943';
    ctx.lineWidth = 1.2;
    ctx.stroke();
    ctx.fillStyle = '#fff3d6';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(text, W / 2, y + 16);
    ctx.restore();
  }

  _fmtNum(n) {
    if (n >= 100000) return (n / 10000).toFixed(1) + '万';
    return String(Math.round(n));
  }
}

module.exports = { ForgeRenderer };
