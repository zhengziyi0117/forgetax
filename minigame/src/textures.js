'use strict';

function seededRng(seed) {
  let s = seed >>> 0;
  return function () {
    s = (s * 1664525 + 1013904223) >>> 0;
    return s / 4294967296;
  };
}

function makeCanvas(platform, w, h) {
  const c = platform.createOffscreenCanvas(w, h);
  if (!c) return null;
  return { canvas: c, ctx: c.getContext('2d'), w, h };
}

function wrapTexture(THREE, canvas, opts) {
  if (!canvas) return null;
  const tex = new THREE.CanvasTexture(canvas);
  if (opts && opts.repeat) {
    tex.wrapS = THREE.RepeatWrapping;
    tex.wrapT = THREE.RepeatWrapping;
    tex.repeat.set(opts.repeat[0], opts.repeat[1]);
  }
  if (opts && opts.srgb && THREE.sRGBEncoding) {
    tex.encoding = THREE.sRGBEncoding;
  }
  tex.anisotropy = 4;
  tex.needsUpdate = true;
  return tex;
}

function createMasonryTextures(THREE, platform) {
  const W = 512, H = 512;
  const col = makeCanvas(platform, W, H);
  const bmp = makeCanvas(platform, W, H);
  const rgh = makeCanvas(platform, W, H);
  if (!col) return {};

  const rng = seededRng(104729);
  const c = col.ctx, b = bmp.ctx, r = rgh.ctx;

  // Deep recessed dark mortar base
  c.fillStyle = '#0e0a09';
  c.fillRect(0, 0, W, H);
  b.fillStyle = '#080808';
  b.fillRect(0, 0, W, H);
  r.fillStyle = '#f2f2f2';
  r.fillRect(0, 0, W, H);

  const rows = 8;
  const cols = 4;
  const rowH = H / rows;
  const colW = W / cols;
  const mortar = 6;

  for (let row = 0; row < rows; row++) {
    const offset = (row % 2) * (colW * 0.5);
    for (let i = -1; i <= cols; i++) {
      const bx = i * colW + offset + mortar * 0.5;
      const by = row * rowH + mortar * 0.5;
      const bw = colW - mortar;
      const bh = rowH - mortar;

      const shade = 0.78 + rng() * 0.42;
      const warm = rng() * 14;
      const red = Math.min(255, Math.round((56 + warm) * shade));
      const grn = Math.min(255, Math.round((43 + warm * 0.65) * shade));
      const blu = Math.min(255, Math.round((37 + warm * 0.4) * shade));

      // Brick face with slight gradient for bevel depth
      const grad = c.createLinearGradient(bx, by, bx, by + bh);
      grad.addColorStop(0, `rgb(${Math.min(255, red + 14)},${Math.min(255, grn + 11)},${Math.min(255, blu + 9)})`);
      grad.addColorStop(0.15, `rgb(${red},${grn},${blu})`);
      grad.addColorStop(0.85, `rgb(${Math.max(0, red - 8)},${Math.max(0, grn - 7)},${Math.max(0, blu - 6)})`);
      grad.addColorStop(1, `rgb(${Math.max(0, red - 22)},${Math.max(0, grn - 18)},${Math.max(0, blu - 16)})`);
      c.fillStyle = grad;
      c.fillRect(bx, by, bw, bh);

      // Subtle inner stone bevel highlight
      c.strokeStyle = 'rgba(255,215,180,0.08)';
      c.lineWidth = 2;
      c.strokeRect(bx + 1.5, by + 1.5, bw - 3, bh - 3);

      // Bump map: bright raised stone with beveled border
      const bVal = Math.round(170 + rng() * 55);
      b.fillStyle = `rgb(${bVal},${bVal},${bVal})`;
      b.fillRect(bx + 2, by + 2, bw - 4, bh - 4);
      b.strokeStyle = '#666666';
      b.lineWidth = 3;
      b.strokeRect(bx + 1, by + 1, bw - 2, bh - 2);

      // Roughness map: stone slightly smoother than mortar
      const rVal = Math.round(180 + rng() * 45);
      r.fillStyle = `rgb(${rVal},${rVal},${rVal})`;
      r.fillRect(bx + 1, by + 1, bw - 2, bh - 2);

      // Stone mineral pits & chisel marks
      for (let p = 0; p < 18; p++) {
        const px = bx + 4 + rng() * (bw - 8);
        const py = by + 4 + rng() * (bh - 8);
        const pr = 1 + rng() * 3.5;
        const dark = rng() > 0.35;
        c.fillStyle = dark ? 'rgba(10,6,5,0.28)' : 'rgba(210,185,160,0.10)';
        c.beginPath();
        c.arc(px, py, pr, 0, Math.PI * 2);
        c.fill();
        b.fillStyle = dark ? 'rgba(30,30,30,0.45)' : 'rgba(245,245,245,0.35)';
        b.beginPath();
        b.arc(px, py, pr, 0, Math.PI * 2);
        b.fill();
      }
    }
  }

  // Subtle soot patches
  for (let s = 0; s < 14; s++) {
    const sx = rng() * W, sy = rng() * H, sr = 35 + rng() * 80;
    const sg = c.createRadialGradient(sx, sy, 0, sx, sy, sr);
    sg.addColorStop(0, 'rgba(8,5,4,0.35)');
    sg.addColorStop(1, 'rgba(8,5,4,0)');
    c.fillStyle = sg;
    c.fillRect(sx - sr, sy - sr, sr * 2, sr * 2);
  }

  return {
    map: wrapTexture(THREE, col.canvas, { repeat: [2.5, 2.5], srgb: true }),
    bumpMap: wrapTexture(THREE, bmp.canvas, { repeat: [2.5, 2.5] }),
    roughnessMap: wrapTexture(THREE, rgh.canvas, { repeat: [2.5, 2.5] })
  };
}

function createForgedIronTextures(THREE, platform) {
  const S = 256;
  const col = makeCanvas(platform, S, S);
  const bmp = makeCanvas(platform, S, S);
  const rgh = makeCanvas(platform, S, S);
  if (!col) return {};

  const rng = seededRng(33291);
  const c = col.ctx, b = bmp.ctx, r = rgh.ctx;

  c.fillStyle = '#2d3138';
  c.fillRect(0, 0, S, S);
  b.fillStyle = '#909090';
  b.fillRect(0, 0, S, S);
  r.fillStyle = '#808080';
  r.fillRect(0, 0, S, S);

  // Peened hammer dimples
  for (let i = 0; i < 240; i++) {
    const x = rng() * S, y = rng() * S, rad = 4 + rng() * 11;
    const cg = c.createRadialGradient(x - rad * 0.25, y - rad * 0.25, 1, x, y, rad);
    cg.addColorStop(0, 'rgba(92,98,112,0.22)');
    cg.addColorStop(0.65, 'rgba(34,38,44,0.20)');
    cg.addColorStop(1, 'rgba(18,20,24,0)');
    c.fillStyle = cg;
    c.beginPath();
    c.arc(x, y, rad, 0, Math.PI * 2);
    c.fill();

    const bg = b.createRadialGradient(x, y, 0, x, y, rad);
    bg.addColorStop(0, 'rgba(40,40,40,0.45)');
    bg.addColorStop(0.75, 'rgba(185,185,185,0.35)');
    bg.addColorStop(1, 'rgba(140,140,140,0)');
    b.fillStyle = bg;
    b.beginPath();
    b.arc(x, y, rad, 0, Math.PI * 2);
    b.fill();

    const rg = r.createRadialGradient(x, y, 0, x, y, rad);
    rg.addColorStop(0, 'rgba(155,155,155,0.35)');
    rg.addColorStop(0.8, 'rgba(75,75,75,0.30)');
    rg.addColorStop(1, 'rgba(128,128,128,0)');
    r.fillStyle = rg;
    r.beginPath();
    r.arc(x, y, rad, 0, Math.PI * 2);
    r.fill();
  }

  // Fine metallic scratches
  for (let i = 0; i < 90; i++) {
    const x1 = rng() * S, y1 = rng() * S;
    const len = 12 + rng() * 35;
    const ang = rng() * Math.PI * 2;
    c.strokeStyle = rng() > 0.5 ? 'rgba(165,175,195,0.14)' : 'rgba(12,14,18,0.20)';
    c.lineWidth = 0.8 + rng() * 1.1;
    c.beginPath();
    c.moveTo(x1, y1);
    c.lineTo(x1 + Math.cos(ang) * len, y1 + Math.sin(ang) * len);
    c.stroke();

    r.strokeStyle = 'rgba(50,50,50,0.35)';
    r.lineWidth = 1;
    r.beginPath();
    r.moveTo(x1, y1);
    r.lineTo(x1 + Math.cos(ang) * len, y1 + Math.sin(ang) * len);
    r.stroke();
  }

  return {
    map: wrapTexture(THREE, col.canvas, { repeat: [2, 2], srgb: true }),
    bumpMap: wrapTexture(THREE, bmp.canvas, { repeat: [2, 2] }),
    roughnessMap: wrapTexture(THREE, rgh.canvas, { repeat: [2, 2] })
  };
}

function createOakWoodTextures(THREE, platform) {
  const S = 256;
  const col = makeCanvas(platform, S, S);
  const bmp = makeCanvas(platform, S, S);
  const rgh = makeCanvas(platform, S, S);
  if (!col) return {};

  const rng = seededRng(55813);
  const c = col.ctx, b = bmp.ctx, r = rgh.ctx;

  c.fillStyle = '#332014';
  c.fillRect(0, 0, S, S);
  b.fillStyle = '#888888';
  b.fillRect(0, 0, S, S);
  r.fillStyle = '#c8c8c8';
  r.fillRect(0, 0, S, S);

  // Longitudinal wood fibers
  for (let i = 0; i < 160; i++) {
    const x = rng() * S;
    const w = 1 + rng() * 4;
    const dark = rng() > 0.45;
    c.fillStyle = dark ? 'rgba(20,10,5,0.32)' : 'rgba(95,62,38,0.22)';
    c.fillRect(x, 0, w, S);
    b.fillStyle = dark ? 'rgba(50,50,50,0.35)' : 'rgba(185,185,185,0.25)';
    b.fillRect(x, 0, w, S);
  }

  // Wavy grain lines
  for (let i = 0; i < 50; i++) {
    const baseX = (i / 50) * S;
    const amp = 2 + rng() * 5;
    const freq = 0.02 + rng() * 0.03;
    const phase = rng() * Math.PI * 2;
    c.strokeStyle = i % 3 === 0 ? 'rgba(14,7,4,0.45)' : 'rgba(78,48,28,0.24)';
    c.lineWidth = 1 + rng() * 1.5;
    c.beginPath();
    b.strokeStyle = i % 3 === 0 ? 'rgba(35,35,35,0.5)' : 'rgba(170,170,170,0.3)';
    b.lineWidth = 1.2;
    b.beginPath();
    for (let y = 0; y <= S; y += 8) {
      const x = baseX + Math.sin(y * freq + phase) * amp;
      if (y === 0) { c.moveTo(x, y); b.moveTo(x, y); }
      else { c.lineTo(x, y); b.lineTo(x, y); }
    }
    c.stroke();
    b.stroke();
  }

  // Plank joints
  for (let j = 1; j < 4; j++) {
    const px = Math.round((j / 4) * S);
    c.fillStyle = 'rgba(10,5,3,0.65)';
    c.fillRect(px - 1, 0, 2, S);
    b.fillStyle = '#151515';
    b.fillRect(px - 1, 0, 3, S);
  }

  return {
    map: wrapTexture(THREE, col.canvas, { repeat: [1.5, 1.5], srgb: true }),
    bumpMap: wrapTexture(THREE, bmp.canvas, { repeat: [1.5, 1.5] }),
    roughnessMap: wrapTexture(THREE, rgh.canvas, { repeat: [1.5, 1.5] })
  };
}

function createBrassTextures(THREE, platform) {
  const S = 256;
  const col = makeCanvas(platform, S, S);
  const bmp = makeCanvas(platform, S, S);
  const rgh = makeCanvas(platform, S, S);
  if (!col) return {};

  const rng = seededRng(77419);
  const c = col.ctx, b = bmp.ctx, r = rgh.ctx;

  const grad = c.createLinearGradient(0, 0, S, S);
  grad.addColorStop(0, '#c89b44');
  grad.addColorStop(0.5, '#dfb865');
  grad.addColorStop(1, '#9f752b');
  c.fillStyle = grad;
  c.fillRect(0, 0, S, S);

  b.fillStyle = '#808080';
  b.fillRect(0, 0, S, S);
  r.fillStyle = '#585858';
  r.fillRect(0, 0, S, S);

  // Subtle patina spots
  for (let i = 0; i < 45; i++) {
    const x = rng() * S, y = rng() * S, rad = 8 + rng() * 24;
    const g = c.createRadialGradient(x, y, 0, x, y, rad);
    g.addColorStop(0, 'rgba(72,50,18,0.22)');
    g.addColorStop(1, 'rgba(72,50,18,0)');
    c.fillStyle = g;
    c.beginPath();
    c.arc(x, y, rad, 0, Math.PI * 2);
    c.fill();
  }

  // Brushed polish streaks
  for (let i = 0; i < 120; i++) {
    const y = rng() * S;
    c.strokeStyle = rng() > 0.5 ? 'rgba(255,240,190,0.16)' : 'rgba(90,62,20,0.14)';
    c.lineWidth = 0.8;
    c.beginPath();
    c.moveTo(0, y);
    c.lineTo(S, y + (rng() - 0.5) * 6);
    c.stroke();

    r.strokeStyle = rng() > 0.5 ? 'rgba(40,40,40,0.25)' : 'rgba(130,130,130,0.22)';
    r.beginPath();
    r.moveTo(0, y);
    r.lineTo(S, y);
    r.stroke();
  }

  return {
    map: wrapTexture(THREE, col.canvas, { repeat: [1, 1], srgb: true }),
    bumpMap: wrapTexture(THREE, bmp.canvas, { repeat: [1, 1] }),
    roughnessMap: wrapTexture(THREE, rgh.canvas, { repeat: [1, 1] })
  };
}

function createBladeSteelTextures(THREE, platform) {
  const S = 256;
  const col = makeCanvas(platform, S, S);
  const bmp = makeCanvas(platform, S, S);
  const emv = makeCanvas(platform, S, S);
  if (!col) return {};

  const rng = seededRng(88123);
  const c = col.ctx, b = bmp.ctx, e = emv.ctx;

  c.fillStyle = '#c9d2de';
  c.fillRect(0, 0, S, S);
  b.fillStyle = '#808080';
  b.fillRect(0, 0, S, S);
  e.fillStyle = '#000000';
  e.fillRect(0, 0, S, S);

  // Damascus folded-steel ripple bands
  for (let i = 0; i < 42; i++) {
    const baseY = (i / 42) * S;
    c.strokeStyle = i % 2 === 0 ? 'rgba(255,255,255,0.22)' : 'rgba(65,78,96,0.24)';
    c.lineWidth = 2.4;
    c.beginPath();
    b.strokeStyle = i % 2 === 0 ? 'rgba(195,195,195,0.35)' : 'rgba(80,80,80,0.35)';
    b.lineWidth = 2;
    b.beginPath();
    for (let x = 0; x <= S; x += 8) {
      const y = baseY + Math.sin(x * 0.055 + i * 0.7) * 5 + Math.cos(x * 0.025 - i * 0.4) * 3;
      if (x === 0) { c.moveTo(x, y); b.moveTo(x, y); }
      else { c.lineTo(x, y); b.lineTo(x, y); }
    }
    c.stroke();
    b.stroke();
  }

  // Fine longitudinal grinding lines
  for (let i = 0; i < 90; i++) {
    const y = rng() * S;
    c.strokeStyle = 'rgba(255,255,255,0.12)';
    c.lineWidth = 0.7;
    c.beginPath();
    c.moveTo(0, y);
    c.lineTo(S, y);
    c.stroke();
  }

  // Molten heat veins for emissive map
  for (let i = 0; i < 16; i++) {
    let x = rng() * S, y = rng() * S;
    e.strokeStyle = 'rgba(255,145,40,0.75)';
    e.lineWidth = 1.6 + rng() * 2.2;
    e.beginPath();
    e.moveTo(x, y);
    for (let s = 0; s < 6; s++) {
      x += (rng() - 0.5) * 44;
      y += (rng() - 0.5) * 44;
      e.lineTo(x, y);
    }
    e.stroke();
  }

  return {
    map: wrapTexture(THREE, col.canvas, { repeat: [1, 2], srgb: true }),
    bumpMap: wrapTexture(THREE, bmp.canvas, { repeat: [1, 2] }),
    emissiveMap: wrapTexture(THREE, emv.canvas, { repeat: [1, 2], srgb: true })
  };
}

function createDragonScaleTextures(THREE, platform) {
  const S = 256;
  const col = makeCanvas(platform, S, S);
  const bmp = makeCanvas(platform, S, S);
  const emv = makeCanvas(platform, S, S);
  if (!col) return {};

  const rng = seededRng(66613);
  const c = col.ctx, b = bmp.ctx, e = emv.ctx;

  c.fillStyle = '#12080a';
  c.fillRect(0, 0, S, S);
  b.fillStyle = '#181818';
  b.fillRect(0, 0, S, S);
  e.fillStyle = '#240402';
  e.fillRect(0, 0, S, S);

  const rows = 10, cols = 8;
  const sw = S / cols, sh = S / rows;

  for (let row = -1; row <= rows; row++) {
    const off = (row % 2) * (sw * 0.5);
    for (let colI = -1; colI <= cols; colI++) {
      const cx = colI * sw + off + sw * 0.5;
      const cy = row * sh + sh * 0.5;
      const tone = 0.8 + rng() * 0.4;

      // Overlapping pointed scale
      const drawScale = (ctx) => {
        ctx.beginPath();
        ctx.moveTo(cx, cy - sh * 0.65);
        ctx.quadraticCurveTo(cx + sw * 0.56, cy - sh * 0.1, cx + sw * 0.46, cy + sh * 0.35);
        ctx.quadraticCurveTo(cx, cy + sh * 0.82, cx - sw * 0.46, cy + sh * 0.35);
        ctx.quadraticCurveTo(cx - sw * 0.56, cy - sh * 0.1, cx, cy - sh * 0.65);
        ctx.closePath();
      };

      const cg = c.createRadialGradient(cx, cy - sh * 0.1, 2, cx, cy + sh * 0.1, sw * 0.7);
      cg.addColorStop(0, `rgb(${Math.round(58 * tone)},${Math.round(22 * tone)},${Math.round(26 * tone)})`);
      cg.addColorStop(0.65, `rgb(${Math.round(30 * tone)},${Math.round(13 * tone)},${Math.round(17 * tone)})`);
      cg.addColorStop(1, '#100608');
      drawScale(c);
      c.fillStyle = cg;
      c.fill();
      c.strokeStyle = 'rgba(130,36,24,0.38)';
      c.lineWidth = 1.1;
      c.stroke();

      // Central scale ridge on bump
      const bg = b.createRadialGradient(cx, cy, 1, cx, cy, sw * 0.65);
      bg.addColorStop(0, '#e5e5e5');
      bg.addColorStop(0.6, '#787878');
      bg.addColorStop(1, '#181818');
      drawScale(b);
      b.fillStyle = bg;
      b.fill();

      // Dark scale interior on emissive (so only cracks between scales glow softly)
      drawScale(e);
      e.fillStyle = '#040101';
      e.fill();
    }
  }

  return {
    map: wrapTexture(THREE, col.canvas, { repeat: [2, 2], srgb: true }),
    bumpMap: wrapTexture(THREE, bmp.canvas, { repeat: [2, 2] }),
    emissiveMap: wrapTexture(THREE, emv.canvas, { repeat: [2, 2], srgb: true })
  };
}

function createDragonEyeTexture(THREE, platform) {
  const S = 256;
  const obj = makeCanvas(platform, S, S);
  if (!obj) return null;
  const ctx = obj.ctx;

  ctx.fillStyle = '#050101';
  ctx.fillRect(0, 0, S, S);

  // Blazing fiery iris
  const g = ctx.createRadialGradient(S * 0.5, S * 0.5, 10, S * 0.5, S * 0.5, S * 0.48);
  g.addColorStop(0, '#fff7c2');
  g.addColorStop(0.22, '#ffae19');
  g.addColorStop(0.55, '#ea380c');
  g.addColorStop(0.85, '#8c1006');
  g.addColorStop(1, '#180202');
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, S, S);

  // Radial iris striations
  ctx.save();
  ctx.translate(S * 0.5, S * 0.5);
  for (let i = 0; i < 64; i++) {
    const a = (i / 64) * Math.PI * 2;
    ctx.strokeStyle = i % 2 === 0 ? 'rgba(255,220,110,0.32)' : 'rgba(90,10,4,0.38)';
    ctx.lineWidth = 1.6;
    ctx.beginPath();
    ctx.moveTo(Math.cos(a) * 18, Math.sin(a) * 18);
    ctx.lineTo(Math.cos(a) * 120, Math.sin(a) * 120);
    ctx.stroke();
  }
  ctx.restore();

  // Razor-sharp vertical dragon slit pupil
  ctx.fillStyle = '#040101';
  ctx.beginPath();
  ctx.moveTo(S * 0.5, S * 0.08);
  ctx.quadraticCurveTo(S * 0.585, S * 0.5, S * 0.5, S * 0.92);
  ctx.quadraticCurveTo(S * 0.415, S * 0.5, S * 0.5, S * 0.08);
  ctx.closePath();
  ctx.fill();

  // Subtle molten specular highlight
  ctx.fillStyle = 'rgba(255,250,220,0.75)';
  ctx.beginPath();
  ctx.ellipse(S * 0.38, S * 0.36, 10, 6, -0.4, 0, Math.PI * 2);
  ctx.fill();

  return wrapTexture(THREE, obj.canvas, { srgb: true });
}

function createAltarClothTexture(THREE, platform) {
  const S = 256;
  const obj = makeCanvas(platform, S, S);
  if (!obj) return null;
  const ctx = obj.ctx;

  ctx.fillStyle = '#4a1016';
  ctx.fillRect(0, 0, S, S);

  // Subtle woven fabric pattern
  ctx.strokeStyle = 'rgba(110,25,32,0.35)';
  ctx.lineWidth = 1;
  for (let i = 0; i < S; i += 6) {
    ctx.beginPath(); ctx.moveTo(i, 0); ctx.lineTo(i, S); ctx.stroke();
    ctx.beginPath(); ctx.moveTo(0, i); ctx.lineTo(S, i); ctx.stroke();
  }

  // Ornate antique gold border
  ctx.strokeStyle = '#c89b3c';
  ctx.lineWidth = 8;
  ctx.strokeRect(10, 10, S - 20, S - 20);
  ctx.strokeStyle = '#f3d078';
  ctx.lineWidth = 2;
  ctx.strokeRect(20, 20, S - 40, S - 40);

  return wrapTexture(THREE, obj.canvas, { srgb: true });
}

function createCalendarTexture(THREE, platform) {
  const W = 256, H = 320;
  const obj = makeCanvas(platform, W, H);
  if (!obj) return null;
  const ctx = obj.ctx;

  // Aged parchment paper
  const g = ctx.createLinearGradient(0, 0, W, H);
  g.addColorStop(0, '#d9ccb2');
  g.addColorStop(0.5, '#cbbca0');
  g.addColorStop(1, '#b5a384');
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, W, H);

  // Header
  ctx.fillStyle = '#3b2416';
  ctx.font = 'bold 22px serif';
  ctx.textAlign = 'center';
  ctx.fillText('24 DAY CONTRACT', W * 0.5, 34);
  ctx.fillRect(18, 44, W - 36, 2);

  // 4 rows x 6 cols = 24 days
  const cols = 6, rows = 4;
  const cellW = (W - 32) / cols;
  const cellH = (H - 72) / rows;
  for (let d = 1; d <= 24; d++) {
    const r = Math.floor((d - 1) / cols);
    const c = (d - 1) % cols;
    const x = 16 + c * cellW;
    const y = 56 + r * cellH;
    ctx.strokeStyle = 'rgba(60,40,25,0.35)';
    ctx.lineWidth = 1;
    ctx.strokeRect(x, y, cellW, cellH);

    ctx.fillStyle = '#382518';
    ctx.font = 'bold 15px sans-serif';
    ctx.textAlign = 'left';
    ctx.fillText(String(d), x + 5, y + 18);

    // Ghost merchant day marker (every 3 days)
    if (d % 3 === 0) {
      ctx.fillStyle = '#2563eb';
      ctx.beginPath();
      ctx.arc(x + cellW - 10, y + cellH - 12, 5, 0, Math.PI * 2);
      ctx.fill();
    }
    // Day 24 dragon skull/crown mark
    if (d === 24) {
      ctx.strokeStyle = '#991b1b';
      ctx.lineWidth = 2.5;
      ctx.beginPath();
      ctx.arc(x + cellW * 0.5, y + cellH * 0.55, 13, 0, Math.PI * 2);
      ctx.stroke();
    }
  }

  return wrapTexture(THREE, obj.canvas, { srgb: true });
}

function createFireSpriteTexture(THREE, platform) {
  const S = 128;
  const obj = makeCanvas(platform, S, S);
  if (!obj) return null;
  const ctx = obj.ctx;
  ctx.clearRect(0, 0, S, S);

  // Soft layered organic flame wisp (NO sharp cone!)
  const g1 = ctx.createRadialGradient(S * 0.5, S * 0.64, 4, S * 0.5, S * 0.52, S * 0.46);
  g1.addColorStop(0, 'rgba(255,255,230,1)');
  g1.addColorStop(0.24, 'rgba(255,210,85,0.92)');
  g1.addColorStop(0.55, 'rgba(245,105,20,0.58)');
  g1.addColorStop(0.82, 'rgba(175,30,5,0.18)');
  g1.addColorStop(1, 'rgba(80,10,0,0)');
  ctx.fillStyle = g1;
  ctx.beginPath();
  ctx.ellipse(S * 0.5, S * 0.54, S * 0.34, S * 0.46, 0, 0, Math.PI * 2);
  ctx.fill();

  // Secondary upper flame tongue
  const g2 = ctx.createRadialGradient(S * 0.5, S * 0.34, 2, S * 0.5, S * 0.34, S * 0.28);
  g2.addColorStop(0, 'rgba(255,230,120,0.75)');
  g2.addColorStop(0.5, 'rgba(255,110,20,0.35)');
  g2.addColorStop(1, 'rgba(255,60,0,0)');
  ctx.fillStyle = g2;
  ctx.beginPath();
  ctx.ellipse(S * 0.5, S * 0.34, S * 0.18, S * 0.3, 0, 0, Math.PI * 2);
  ctx.fill();

  return wrapTexture(THREE, obj.canvas, { srgb: true });
}

function createGlowSpriteTexture(THREE, platform) {
  const S = 128;
  const obj = makeCanvas(platform, S, S);
  if (!obj) return null;
  const ctx = obj.ctx;
  const g = ctx.createRadialGradient(S * 0.5, S * 0.5, 0, S * 0.5, S * 0.5, S * 0.5);
  g.addColorStop(0, 'rgba(255,255,255,1)');
  g.addColorStop(0.25, 'rgba(255,235,190,0.65)');
  g.addColorStop(0.6, 'rgba(255,160,60,0.18)');
  g.addColorStop(1, 'rgba(255,120,20,0)');
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, S, S);
  return wrapTexture(THREE, obj.canvas, { srgb: true });
}

function createSmokeSpriteTexture(THREE, platform) {
  const S = 128;
  const obj = makeCanvas(platform, S, S);
  if (!obj) return null;
  const ctx = obj.ctx;
  const blobs = [
    [0.5, 0.5, 0.42, 0.45],
    [0.36, 0.48, 0.28, 0.32],
    [0.64, 0.52, 0.30, 0.30],
    [0.5, 0.38, 0.26, 0.28]
  ];
  for (let i = 0; i < blobs.length; i++) {
    const [bx, by, br, a] = blobs[i];
    const g = ctx.createRadialGradient(S * bx, S * by, 0, S * bx, S * by, S * br);
    g.addColorStop(0, `rgba(180,175,185,${a})`);
    g.addColorStop(0.6, `rgba(110,105,115,${a * 0.45})`);
    g.addColorStop(1, 'rgba(60,55,65,0)');
    ctx.fillStyle = g;
    ctx.fillRect(0, 0, S, S);
  }
  return wrapTexture(THREE, obj.canvas, { srgb: true });
}

function createSparkSpriteTexture(THREE, platform) {
  const W = 128, H = 64;
  const obj = makeCanvas(platform, W, H);
  if (!obj) return null;
  const ctx = obj.ctx;
  const g = ctx.createRadialGradient(W * 0.5, H * 0.5, 2, W * 0.5, H * 0.5, W * 0.48);
  g.addColorStop(0, 'rgba(255,255,240,1)');
  g.addColorStop(0.3, 'rgba(255,215,90,0.85)');
  g.addColorStop(0.7, 'rgba(255,115,20,0.3)');
  g.addColorStop(1, 'rgba(255,60,0,0)');
  ctx.fillStyle = g;
  ctx.beginPath();
  ctx.ellipse(W * 0.5, H * 0.5, W * 0.48, H * 0.36, 0, 0, Math.PI * 2);
  ctx.fill();
  return wrapTexture(THREE, obj.canvas, { srgb: true });
}

function createForgeEnvMap(THREE, renderer) {
  if (!THREE.PMREMGenerator || !renderer) return null;
  try {
    const pmrem = new THREE.PMREMGenerator(renderer);
    pmrem.compileEquirectangularShader();
    const envScene = new THREE.Scene();
    envScene.background = new THREE.Color(0x0c0a0f);

    // Warm blazing hearth panel (left)
    const hearthMat = new THREE.MeshBasicMaterial({ color: new THREE.Color(3.2, 1.35, 0.35) });
    const hearthPanel = new THREE.Mesh(new THREE.PlaneGeometry(8, 6), hearthMat);
    hearthPanel.position.set(-8, 1.5, 0);
    hearthPanel.lookAt(0, 1, 0);
    envScene.add(hearthPanel);

    // Warm golden overhead workshop lantern strip
    const topMat = new THREE.MeshBasicMaterial({ color: new THREE.Color(2.2, 1.65, 0.95) });
    const topPanel = new THREE.Mesh(new THREE.PlaneGeometry(9, 4), topMat);
    topPanel.position.set(0.5, 7, 1.5);
    topPanel.lookAt(0, 0, 0);
    envScene.add(topPanel);

    // Cool steel-blue rim panel (right/back) for metallic contrast
    const rimMat = new THREE.MeshBasicMaterial({ color: new THREE.Color(0.55, 0.85, 1.55) });
    const rimPanel = new THREE.Mesh(new THREE.PlaneGeometry(8, 5), rimMat);
    rimPanel.position.set(8, 3, -4);
    rimPanel.lookAt(0, 1, 0);
    envScene.add(rimPanel);

    // Subtle crimson cavern glow from behind
    const dragMat = new THREE.MeshBasicMaterial({ color: new THREE.Color(1.4, 0.35, 0.18) });
    const dragPanel = new THREE.Mesh(new THREE.PlaneGeometry(6, 4), dragMat);
    dragPanel.position.set(0, 1.5, -9);
    dragPanel.lookAt(0, 1, 0);
    envScene.add(dragPanel);

    const rt = pmrem.fromScene(envScene, 0.04);
    pmrem.dispose();
    return rt.texture;
  } catch (e) {
    return null;
  }
}

function createTextureSuite(THREE, platform, renderer) {
  return {
    masonry: createMasonryTextures(THREE, platform),
    forgedIron: createForgedIronTextures(THREE, platform),
    oakWood: createOakWoodTextures(THREE, platform),
    brass: createBrassTextures(THREE, platform),
    bladeSteel: createBladeSteelTextures(THREE, platform),
    dragonScales: createDragonScaleTextures(THREE, platform),
    dragonEye: createDragonEyeTexture(THREE, platform),
    altarCloth: createAltarClothTexture(THREE, platform),
    calendar: createCalendarTexture(THREE, platform),
    fireSprite: createFireSpriteTexture(THREE, platform),
    glowSprite: createGlowSpriteTexture(THREE, platform),
    smokeSprite: createSmokeSpriteTexture(THREE, platform),
    sparkSprite: createSparkSpriteTexture(THREE, platform),
    envMap: createForgeEnvMap(THREE, renderer)
  };
}

module.exports = { createTextureSuite };
