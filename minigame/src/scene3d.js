'use strict';

const DATA = require('./data');
const { createTextureSuite } = require('./textures');

function getSwordPalette(level) {
  if (level >= 30) {
    return { blade: 0xfff5d6, emissive: 0xffb703, emIntensity: 0.95, guard: 0xfacc15, grip: 0x5c1908, gem: 0xffffff, rough: 0.14, metal: 0.96, aura: true, style: 'seraphic' };
  }
  if (level >= 20) {
    return { blade: 0x3b1d2e, emissive: 0xe11d48, emIntensity: 0.85, guard: 0xf43f5e, grip: 0x2a0818, gem: 0xfde047, rough: 0.18, metal: 0.94, aura: true, style: 'runeblade' };
  }
  if (level >= 15) {
    return { blade: 0xfde68a, emissive: 0xea580c, emIntensity: 0.52, guard: 0xeab308, grip: 0x451a03, gem: 0xfef08a, rough: 0.2, metal: 0.94, aura: false, style: 'royal' };
  }
  if (level >= 10) {
    return { blade: 0x9ec5fe, emissive: 0x2563eb, emIntensity: 0.38, guard: 0x38bdf8, grip: 0x1e293b, gem: 0x7dd3fc, rough: 0.22, metal: 0.92, aura: false, style: 'azure' };
  }
  if (level >= 5) {
    return { blade: 0xdbe6f5, emissive: 0x3b82f6, emIntensity: 0.14, guard: 0xc89b44, grip: 0x3b1e0e, gem: 0x38bdf8, rough: 0.28, metal: 0.9, aura: false, style: 'tempered' };
  }
  if (level >= 1) {
    return { blade: 0xbac4d1, emissive: 0x000000, emIntensity: 0.0, guard: 0x947952, grip: 0x3d2415, gem: 0x94a3b8, rough: 0.36, metal: 0.86, aura: false, style: 'steel' };
  }
  return { blade: 0x78818c, emissive: 0x000000, emIntensity: 0.0, guard: 0x5c534b, grip: 0x362216, gem: 0x64748b, rough: 0.52, metal: 0.78, aura: false, style: 'iron' };
}

// Custom diamond-cross-section beveled 3D sword blade (BufferGeometry)
function createBeveledBladeGeometry(THREE, length, baseW, tipW, thickness) {
  const sections = 10;
  const positions = [];
  const uvs = [];
  const indices = [];

  for (let i = 0; i <= sections; i++) {
    const t = i / sections;
    const x = t * length;
    let halfW, halfT;
    if (t < 0.76) {
      const k = t / 0.76;
      halfW = (baseW * (1 - k) + tipW * k) * 0.5;
      halfT = thickness * (1 - k * 0.25) * 0.5;
    } else {
      const k = (t - 0.76) / 0.24;
      const ease = 1 - k * k;
      halfW = tipW * 0.5 * ease;
      halfT = thickness * 0.75 * 0.5 * (1 - k);
    }
    // 4 vertices around diamond cross-section: top-ridge, front-edge, bottom-ridge, back-edge
    positions.push(
      x, halfT, 0,
      x, 0, halfW,
      x, -halfT, 0,
      x, 0, -halfW
    );
    uvs.push(
      0.5, t,
      1.0, t,
      0.5, t,
      0.0, t
    );
  }

  for (let i = 0; i < sections; i++) {
    const a = i * 4;
    const b = (i + 1) * 4;
    // 4 bevel faces per segment
    for (let f = 0; f < 4; f++) {
      const fNext = (f + 1) % 4;
      indices.push(a + f, b + f, b + fNext);
      indices.push(a + f, b + fNext, a + fNext);
    }
  }

  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geo.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2));
  geo.setIndex(indices);
  geo.computeVertexNormals();
  return geo;
}

// Sculpted winged crossguard (ExtrudeGeometry with bevels)
function createCrossguardGeometry(THREE, span, style) {
  const s = new THREE.Shape();
  const h = span * 0.5;
  if (style === 'seraphic' || style === 'royal' || style === 'runeblade') {
    s.moveTo(-0.045, -h);
    s.quadraticCurveTo(0.03, -h * 0.65, 0.055, -h * 0.22);
    s.lineTo(0.075, 0);
    s.lineTo(0.055, h * 0.22);
    s.quadraticCurveTo(0.03, h * 0.65, -0.045, h);
    s.quadraticCurveTo(-0.08, h * 0.55, -0.055, 0);
    s.quadraticCurveTo(-0.08, -h * 0.55, -0.045, -h);
  } else {
    s.moveTo(-0.032, -h);
    s.lineTo(0.042, -h * 0.85);
    s.lineTo(0.052, 0);
    s.lineTo(0.042, h * 0.85);
    s.lineTo(-0.032, h);
    s.lineTo(-0.052, h * 0.4);
    s.lineTo(-0.052, -h * 0.4);
    s.closePath();
  }
  const geo = new THREE.ExtrudeGeometry(s, {
    depth: 0.068,
    bevelEnabled: true,
    bevelThickness: 0.014,
    bevelSize: 0.012,
    bevelSegments: 2
  });
  geo.center();
  return geo;
}

function buildSculptedSword(THREE, tex, level, opts) {
  const pal = getSwordPalette(level);
  const scale = (opts && opts.scale) || 1;
  const g = new THREE.Group();

  const isHeavy = level >= 15;
  const bladeLen = isHeavy ? 1.56 : 1.38;
  const baseW = isHeavy ? 0.20 : 0.16;
  const tipW = isHeavy ? 0.13 : 0.10;
  const thick = isHeavy ? 0.056 : 0.044;

  // 1. Beveled Diamond-Cross-Section Blade
  const bladeMat = new THREE.MeshStandardMaterial({
    color: pal.blade,
    map: tex.bladeSteel.map || null,
    bumpMap: tex.bladeSteel.bumpMap || null,
    bumpScale: 0.008,
    emissive: new THREE.Color(pal.emissive),
    emissiveMap: level >= 15 ? (tex.bladeSteel.emissiveMap || null) : null,
    emissiveIntensity: pal.emIntensity,
    roughness: pal.rough,
    metalness: pal.metal
  });
  const bladeGeo = createBeveledBladeGeometry(THREE, bladeLen, baseW, tipW, thick);
  const blade = new THREE.Mesh(bladeGeo, bladeMat);
  blade.position.x = -0.32;
  blade.castShadow = true;
  blade.receiveShadow = true;
  g.add(blade);

  // 2. Recessed Dark Fuller (血槽) along both faces
  const fullerMat = new THREE.MeshStandardMaterial({
    color: level >= 20 ? 0xff4d6d : 0x1e2430,
    emissive: level >= 15 ? new THREE.Color(pal.emissive) : new THREE.Color(0x000000),
    emissiveIntensity: level >= 15 ? 0.85 : 0,
    roughness: 0.35,
    metalness: 0.9
  });
  const fullerGeo = new THREE.BoxGeometry(bladeLen * 0.62, thick * 0.96, 0.024);
  const fuller = new THREE.Mesh(fullerGeo, fullerMat);
  fuller.position.set(-0.32 + bladeLen * 0.34, 0, 0);
  g.add(fuller);

  // 3. Sculpted Crossguard
  const guardMat = new THREE.MeshStandardMaterial({
    color: pal.guard,
    map: tex.brass.map || null,
    bumpMap: tex.brass.bumpMap || null,
    bumpScale: 0.006,
    roughness: 0.26,
    metalness: 0.9
  });
  const guardSpan = isHeavy ? 0.50 : 0.40;
  const guardGeo = createCrossguardGeometry(THREE, guardSpan, pal.style);
  const guard = new THREE.Mesh(guardGeo, guardMat);
  guard.rotation.x = Math.PI / 2;
  guard.position.set(-0.34, 0, 0);
  guard.castShadow = true;
  g.add(guard);

  // Central Gem Medallion on Guard
  const gemMat = new THREE.MeshStandardMaterial({
    color: pal.gem,
    emissive: new THREE.Color(pal.emissive || pal.gem),
    emissiveIntensity: level >= 5 ? 0.9 : 0.25,
    roughness: 0.12,
    metalness: 0.2
  });
  const gem = new THREE.Mesh(new THREE.OctahedronGeometry(0.044, 0), gemMat);
  gem.scale.set(0.85, 1.3, 0.85);
  gem.position.set(-0.34, 0, 0);
  g.add(gem);

  // 4. Contoured Ribbed Leather Grip (LatheGeometry)
  const gripPts = [];
  for (let i = 0; i <= 12; i++) {
    const t = i / 12;
    const rib = Math.sin(t * Math.PI * 10) * 0.004;
    const r = 0.032 + Math.sin(t * Math.PI) * 0.008 + rib;
    gripPts.push(new THREE.Vector2(r, t * 0.42));
  }
  const gripGeo = new THREE.LatheGeometry(gripPts, 14);
  const gripMat = new THREE.MeshStandardMaterial({
    color: pal.grip,
    map: tex.oakWood.map || null,
    roughness: 0.78,
    metalness: 0.12
  });
  const grip = new THREE.Mesh(gripGeo, gripMat);
  grip.rotation.z = Math.PI / 2;
  grip.position.set(-0.36, 0, 0);
  g.add(grip);

  // Metallic grip rings
  for (let i = 0; i < 3; i++) {
    const ring = new THREE.Mesh(new THREE.TorusGeometry(0.039, 0.006, 8, 16), guardMat);
    ring.rotation.y = Math.PI / 2;
    ring.position.set(-0.44 - i * 0.12, 0, 0);
    g.add(ring);
  }

  // 5. Faceted Pommel
  const pommel = new THREE.Mesh(new THREE.OctahedronGeometry(0.058, 1), guardMat);
  pommel.scale.set(1.2, 0.9, 0.9);
  pommel.position.set(-0.82, 0, 0);
  g.add(pommel);

  // 6. High-tier Radiant Aura Ring & Glow Sprite (+20 / +30)
  let auraMesh = null;
  if (pal.aura) {
    const auraMat = new THREE.MeshBasicMaterial({
      color: level >= 30 ? 0xfef08a : 0xf43f5e,
      transparent: true,
      opacity: 0.45,
      blending: THREE.AdditiveBlending,
      depthWrite: false
    });
    auraMesh = new THREE.Mesh(new THREE.TorusGeometry(0.24, 0.011, 8, 32), auraMat);
    auraMesh.rotation.y = Math.PI / 2;
    auraMesh.position.set(0.35, 0, 0);
    g.add(auraMesh);
  }

  g.scale.setScalar(scale);
  g.userData = { bladeMat, fullerMat, guardMat, gemMat, auraMesh, level, basePal: pal };
  return g;
}

// 20 genuinely distinct sculpted 3D Relic Miniatures
function buildRelicModel3D(THREE, tex, relicId, rarity) {
  const g = new THREE.Group();
  const rarColor = rarity === 'legendary' ? 0xf59e0b : (rarity === 'rare' ? 0x38bdf8 : 0xcbd5e1);
  const emColor = rarity === 'legendary' ? 0xd97706 : (rarity === 'rare' ? 0x0284c7 : 0x334155);

  const brassMat = new THREE.MeshStandardMaterial({
    color: 0xdcb35c,
    map: tex.brass.map || null,
    bumpMap: tex.brass.bumpMap || null,
    bumpScale: 0.006,
    roughness: 0.25,
    metalness: 0.92
  });
  const ironMat = new THREE.MeshStandardMaterial({
    color: 0x4b5563,
    map: tex.forgedIron.map || null,
    bumpMap: tex.forgedIron.bumpMap || null,
    bumpScale: 0.01,
    roughness: 0.38,
    metalness: 0.86
  });
  const accentMat = new THREE.MeshStandardMaterial({
    color: rarColor,
    emissive: new THREE.Color(emColor),
    emissiveIntensity: 0.45,
    roughness: 0.22,
    metalness: 0.82
  });
  const boneMat = new THREE.MeshStandardMaterial({ color: 0xe7dec8, roughness: 0.62, metalness: 0.08 });
  const glassMat = new THREE.MeshStandardMaterial({
    color: 0xa5f3fc,
    emissive: 0x0e7490,
    emissiveIntensity: 0.35,
    transparent: true,
    opacity: 0.65,
    roughness: 0.08,
    metalness: 0.1
  });

  if (relicId === 'undertaker_chalice') {
    const pts = [
      new THREE.Vector2(0.0, 0), new THREE.Vector2(0.11, 0), new THREE.Vector2(0.09, 0.03),
      new THREE.Vector2(0.025, 0.05), new THREE.Vector2(0.032, 0.14), new THREE.Vector2(0.022, 0.18),
      new THREE.Vector2(0.13, 0.24), new THREE.Vector2(0.145, 0.35), new THREE.Vector2(0.125, 0.36),
      new THREE.Vector2(0.095, 0.25)
    ];
    const cup = new THREE.Mesh(new THREE.LatheGeometry(pts, 20), brassMat);
    cup.position.y = -0.17;
    g.add(cup);
    const wine = new THREE.Mesh(new THREE.CylinderGeometry(0.115, 0.09, 0.04, 16), new THREE.MeshStandardMaterial({ color: 0x991b1b, emissive: 0x7f1d1d, emissiveIntensity: 0.6, roughness: 0.15 }));
    wine.position.y = 0.14;
    g.add(wine);
  } else if (relicId === 'split_crown') {
    const band = new THREE.Mesh(new THREE.TorusGeometry(0.13, 0.026, 10, 24), brassMat);
    band.rotation.x = Math.PI / 2;
    band.position.y = -0.05;
    g.add(band);
    for (let i = 0; i < 6; i++) {
      if (i === 2) continue; // jagged split gap!
      const a = (i / 6) * Math.PI * 2;
      const spike = new THREE.Mesh(new THREE.ConeGeometry(0.032, 0.14, 5), brassMat);
      spike.position.set(Math.cos(a) * 0.13, 0.04, Math.sin(a) * 0.13);
      spike.rotation.z = -Math.cos(a) * 0.18;
      spike.rotation.x = Math.sin(a) * 0.18;
      g.add(spike);
    }
    const ruby = new THREE.Mesh(new THREE.OctahedronGeometry(0.034, 0), new THREE.MeshStandardMaterial({ color: 0xef4444, emissive: 0x991b1b, emissiveIntensity: 0.7, roughness: 0.15 }));
    ruby.position.set(0, -0.04, 0.145);
    g.add(ruby);
  } else if (relicId === 'giant_spine') {
    for (let i = 0; i < 5; i++) {
      const y = -0.15 + i * 0.075;
      const curveZ = Math.sin(i * 0.55) * 0.03;
      const v = new THREE.Mesh(new THREE.CylinderGeometry(0.058, 0.05, 0.046, 10), boneMat);
      v.position.set(0, y, curveZ);
      g.add(v);
      const wing = new THREE.Mesh(new THREE.BoxGeometry(0.22, 0.02, 0.03), boneMat);
      wing.position.set(0, y, curveZ - 0.02);
      g.add(wing);
      const fin = new THREE.Mesh(new THREE.ConeGeometry(0.02, 0.06, 4), boneMat);
      fin.rotation.x = -Math.PI / 2;
      fin.position.set(0, y, curveZ - 0.065);
      g.add(fin);
    }
  } else if (relicId === 'cracked_joint') {
    const leftP = new THREE.Mesh(new THREE.BoxGeometry(0.11, 0.24, 0.035), ironMat);
    leftP.position.set(-0.075, 0, 0);
    leftP.rotation.z = 0.1;
    const rightP = new THREE.Mesh(new THREE.BoxGeometry(0.11, 0.24, 0.035), ironMat);
    rightP.position.set(0.075, 0, 0);
    rightP.rotation.z = -0.1;
    g.add(leftP, rightP);
    const glowSeam = new THREE.Mesh(new THREE.BoxGeometry(0.022, 0.20, 0.04), new THREE.MeshBasicMaterial({ color: 0xff7b00 }));
    g.add(glowSeam);
    for (let r = -1; r <= 1; r += 2) {
      for (let c = -1; c <= 1; c += 2) {
        const rivet = new THREE.Mesh(new THREE.SphereGeometry(0.016, 8, 8), brassMat);
        rivet.position.set(c * 0.09, r * 0.08, 0.022);
        g.add(rivet);
      }
    }
  } else if (relicId === 'broken_excalibur') {
    const mini = buildSculptedSword(THREE, tex, 16, { scale: 0.26 });
    mini.rotation.z = Math.PI / 2 - 0.35;
    mini.position.set(0.02, -0.02, 0);
    g.add(mini);
  } else if (relicId === 'focus_censer' || relicId === 'star_hammer') {
    // Ornate Brass & Glass Hourglass (just like ForgeTax's iconic vending relic!)
    const topCap = new THREE.Mesh(new THREE.CylinderGeometry(0.12, 0.12, 0.025, 16), brassMat);
    topCap.position.y = 0.16;
    const botCap = topCap.clone();
    botCap.position.y = -0.16;
    g.add(topCap, botCap);
    for (let i = 0; i < 3; i++) {
      const a = (i / 3) * Math.PI * 2;
      const rod = new THREE.Mesh(new THREE.CylinderGeometry(0.01, 0.01, 0.32, 8), brassMat);
      rod.position.set(Math.cos(a) * 0.1, 0, Math.sin(a) * 0.1);
      g.add(rod);
    }
    const upperGlass = new THREE.Mesh(new THREE.ConeGeometry(0.085, 0.15, 14), glassMat);
    upperGlass.rotation.x = Math.PI;
    upperGlass.position.y = 0.075;
    const lowerGlass = new THREE.Mesh(new THREE.ConeGeometry(0.085, 0.15, 14), glassMat);
    lowerGlass.position.y = -0.075;
    const sand = new THREE.Mesh(new THREE.ConeGeometry(0.068, 0.09, 12), new THREE.MeshStandardMaterial({ color: 0xfde047, emissive: 0xd97706, emissiveIntensity: 0.7 }));
    sand.position.y = -0.10;
    g.add(upperGlass, lowerGlass, sand);
  } else if (relicId === 'wire_sheath') {
    const sheath = new THREE.Mesh(new THREE.BoxGeometry(0.08, 0.32, 0.038), new THREE.MeshStandardMaterial({ color: 0x3b1d0f, roughness: 0.75 }));
    g.add(sheath);
    for (let i = 0; i < 5; i++) {
      const coil = new THREE.Mesh(new THREE.TorusGeometry(0.054, 0.008, 8, 16), ironMat);
      coil.rotation.x = Math.PI / 2 + 0.25;
      coil.position.y = -0.11 + i * 0.055;
      g.add(coil);
    }
  } else if (relicId === 'steady_anvil' || relicId === 'unyielding_stone') {
    // Mini sculpted anvil talisman
    const base = new THREE.Mesh(new THREE.BoxGeometry(0.22, 0.06, 0.12), ironMat);
    base.position.y = -0.11;
    const waist = new THREE.Mesh(new THREE.BoxGeometry(0.12, 0.10, 0.09), ironMat);
    waist.position.y = -0.03;
    const top = new THREE.Mesh(new THREE.BoxGeometry(0.24, 0.07, 0.11), accentMat);
    top.position.y = 0.05;
    const horn = new THREE.Mesh(new THREE.ConeGeometry(0.045, 0.13, 10), accentMat);
    horn.rotation.z = -Math.PI / 2;
    horn.position.set(0.17, 0.055, 0);
    g.add(base, waist, top, horn);
  } else if (relicId === 'twin_seal') {
    // Interlocking twin rings (like ForgeTax's knot relic!)
    const r1 = new THREE.Mesh(new THREE.TorusGeometry(0.10, 0.022, 10, 24), brassMat);
    r1.position.x = -0.055;
    r1.rotation.y = 0.4;
    const r2 = new THREE.Mesh(new THREE.TorusGeometry(0.10, 0.022, 10, 24), accentMat);
    r2.position.x = 0.055;
    r2.rotation.y = -0.4;
    const pin = new THREE.Mesh(new THREE.CylinderGeometry(0.015, 0.015, 0.18, 8), brassMat);
    pin.rotation.z = -0.6;
    g.add(r1, r2, pin);
  } else if (relicId === 'greed_scale') {
    const post = new THREE.Mesh(new THREE.CylinderGeometry(0.016, 0.035, 0.28, 10), brassMat);
    const beam = new THREE.Mesh(new THREE.BoxGeometry(0.28, 0.018, 0.018), brassMat);
    beam.position.y = 0.11;
    const panL = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.04, 0.02, 12), brassMat);
    panL.position.set(-0.12, -0.02, 0);
    const panR = panL.clone();
    panR.position.set(0.12, 0.01, 0);
    g.add(post, beam, panL, panR);
  } else if (relicId === 'zealot_bellows') {
    const body = new THREE.Mesh(new THREE.ConeGeometry(0.13, 0.24, 6), new THREE.MeshStandardMaterial({ color: 0x5c2415, roughness: 0.7 }));
    body.rotation.x = Math.PI / 2;
    const nozzle = new THREE.Mesh(new THREE.CylinderGeometry(0.018, 0.035, 0.12, 10), brassMat);
    nozzle.rotation.x = Math.PI / 2;
    nozzle.position.z = 0.14;
    g.add(body, nozzle);
  } else if (relicId === 'ember_armor' || relicId === 'pain_temper') {
    // Layered burning pauldron / heated ingot
    const plate = new THREE.Mesh(new THREE.CylinderGeometry(0.12, 0.15, 0.22, 6, 1, false, 0, Math.PI), ironMat);
    plate.rotation.y = -Math.PI / 2;
    const core = new THREE.Mesh(new THREE.OctahedronGeometry(0.08, 0), new THREE.MeshStandardMaterial({ color: 0xff6b00, emissive: 0xff4500, emissiveIntensity: 1.1 }));
    g.add(plate, core);
  } else if (relicId === 'gilded_hilt' || relicId === 'royal_seal') {
    // Royal signet stamp / ornate hilt
    const base = new THREE.Mesh(new THREE.CylinderGeometry(0.11, 0.12, 0.06, 16), brassMat);
    base.position.y = -0.10;
    const handle = new THREE.Mesh(new THREE.CylinderGeometry(0.035, 0.055, 0.16, 12), new THREE.MeshStandardMaterial({ color: 0x7f1d1d, roughness: 0.5 }));
    handle.position.y = 0.02;
    const finial = new THREE.Mesh(new THREE.SphereGeometry(0.055, 12, 12), accentMat);
    finial.position.y = 0.12;
    g.add(base, handle, finial);
  } else if (relicId === 'ash_tax') {
    // Rolled dark parchment scroll with wax seal
    const scroll = new THREE.Mesh(new THREE.CylinderGeometry(0.055, 0.055, 0.26, 14), boneMat);
    scroll.rotation.z = 0.35;
    const seal = new THREE.Mesh(new THREE.CylinderGeometry(0.036, 0.036, 0.02, 12), new THREE.MeshStandardMaterial({ color: 0xb91c1c, roughness: 0.35 }));
    seal.rotation.x = Math.PI / 2;
    seal.position.set(0, 0, 0.056);
    g.add(scroll, seal);
  } else if (relicId === 'swift_arm') {
    // Winged bracer
    const cuff = new THREE.Mesh(new THREE.CylinderGeometry(0.085, 0.075, 0.20, 14, 1, true), ironMat);
    cuff.material.side = THREE.DoubleSide;
    const wingL = new THREE.Mesh(new THREE.ConeGeometry(0.04, 0.16, 4), accentMat);
    wingL.position.set(-0.11, 0.04, 0);
    wingL.rotation.z = 0.65;
    const wingR = wingL.clone();
    wingR.position.set(0.11, 0.04, 0);
    wingR.rotation.z = -0.65;
    g.add(cuff, wingL, wingR);
  } else {
    // Default ornate forged talisman (smith_will, etc.)
    const ring = new THREE.Mesh(new THREE.TorusGeometry(0.12, 0.018, 10, 24), brassMat);
    const core = new THREE.Mesh(new THREE.OctahedronGeometry(0.08, 0), accentMat);
    g.add(ring, core);
  }

  return g;
}

// Sculpted High-Detail Menacing Dragon Head (ZERO cube boxes!)
function buildSculptedDragonHead(THREE, tex, isBoss) {
  const g = new THREE.Group();

  const scaleMat = new THREE.MeshStandardMaterial({
    color: 0x261419,
    map: tex.dragonScales.map || null,
    bumpMap: tex.dragonScales.bumpMap || null,
    bumpScale: 0.035,
    emissive: new THREE.Color(0x5a0d08),
    emissiveMap: tex.dragonScales.emissiveMap || null,
    emissiveIntensity: 0.55,
    roughness: 0.58,
    metalness: 0.28
  });

  const hornMat = new THREE.MeshStandardMaterial({
    color: 0x1c1412,
    map: tex.oakWood.map || null,
    bumpMap: tex.oakWood.bumpMap || null,
    bumpScale: 0.02,
    roughness: 0.42,
    metalness: 0.22
  });

  const fangMat = new THREE.MeshStandardMaterial({
    color: 0xefe7d6,
    roughness: 0.3,
    metalness: 0.1
  });

  // 1. Cranium / Back Skull (tapered faceted dome)
  const craniumGeo = new THREE.DodecahedronGeometry(0.76, 1);
  craniumGeo.scale(1.12, 0.88, 1.25);
  const cranium = new THREE.Mesh(craniumGeo, scaleMat);
  cranium.position.set(0, 0.18, -0.35);
  g.add(cranium);

  // 2. Tapered Angular Snout (ExtrudeGeometry side-profile or tapered multi-hull)
  const snoutGeo = new THREE.CylinderGeometry(0.22, 0.62, 1.24, 6);
  snoutGeo.rotateX(Math.PI / 2);
  snoutGeo.scale(1.05, 0.66, 1.0);
  const snout = new THREE.Mesh(snoutGeo, scaleMat);
  snout.position.set(0, 0.02, 0.48);
  g.add(snout);

  // Nasal Ridge Crest & Nostril Flanges
  for (let i = 0; i < 4; i++) {
    const spike = new THREE.Mesh(new THREE.ConeGeometry(0.055 - i * 0.008, 0.18 - i * 0.02, 5), hornMat);
    spike.position.set(0, 0.34 - i * 0.045, 0.18 + i * 0.22);
    spike.rotation.x = -0.38;
    g.add(spike);
  }
  for (let side = -1; side <= 1; side += 2) {
    const nostril = new THREE.Mesh(new THREE.SphereGeometry(0.075, 8, 8), new THREE.MeshBasicMaterial({ color: 0x2a0602 }));
    nostril.scale.set(0.7, 0.55, 1.1);
    nostril.position.set(side * 0.17, 0.11, 0.96);
    g.add(nostril);
  }

  // 3. Heavy Armored Brow Ridges & Cheekbone Spikes
  for (let side = -1; side <= 1; side += 2) {
    const brow = new THREE.Mesh(new THREE.BoxGeometry(0.50, 0.13, 0.48), scaleMat);
    brow.position.set(side * 0.36, 0.36, 0.24);
    brow.rotation.z = side * -0.26;
    brow.rotation.y = side * 0.28;
    g.add(brow);

    // Cheekbone spikes (3 swept-back spikes per side)
    for (let k = 0; k < 3; k++) {
      const sp = new THREE.Mesh(new THREE.ConeGeometry(0.065 - k * 0.012, 0.38 - k * 0.06, 6), hornMat);
      sp.position.set(side * (0.64 + k * 0.05), -0.08 - k * 0.11, -0.06 - k * 0.16);
      sp.rotation.z = side * -1.15;
      sp.rotation.x = -0.45;
      g.add(sp);
    }
  }

  // 4. Swept-Back Curved Ribbed Horns (TubeGeometry along CatmullRomCurve3!)
  for (let side = -1; side <= 1; side += 2) {
    const curve = new THREE.CatmullRomCurve3([
      new THREE.Vector3(side * 0.36, 0.46, -0.15),
      new THREE.Vector3(side * 0.68, 0.85, -0.58),
      new THREE.Vector3(side * 0.92, 1.18, -1.08),
      new THREE.Vector3(side * 0.82, 1.48, -1.52)
    ]);
    const hornGeo = new THREE.TubeGeometry(curve, 18, 0.11, 8, false);
    // Taper radius toward tip by adjusting vertices
    const pos = hornGeo.attributes.position;
    for (let i = 0; i < pos.count; i++) {
      const ringIdx = Math.floor(i / 9);
      const t = ringIdx / 18;
      const center = curve.getPoint(Math.min(1, t));
      const taper = Math.max(0.14, 1 - t * 0.88);
      const rib = 1 + Math.sin(t * Math.PI * 16) * 0.08;
      const s = taper * rib;
      pos.setXYZ(
        i,
        center.x + (pos.getX(i) - center.x) * s,
        center.y + (pos.getY(i) - center.y) * s,
        center.z + (pos.getZ(i) - center.z) * s
      );
    }
    hornGeo.computeVertexNormals();
    const horn = new THREE.Mesh(hornGeo, hornMat);
    g.add(horn);

    // Secondary smaller lower horn
    const subCurve = new THREE.CatmullRomCurve3([
      new THREE.Vector3(side * 0.56, 0.25, -0.35),
      new THREE.Vector3(side * 0.92, 0.38, -0.78),
      new THREE.Vector3(side * 1.12, 0.52, -1.18)
    ]);
    const subHorn = new THREE.Mesh(new THREE.TubeGeometry(subCurve, 10, 0.06, 7, false), hornMat);
    g.add(subHorn);
  }

  // 5. Piercing Glowing Fiery Slit Eyes + Additive Eye-Glow Halos
  const eyeMat = new THREE.MeshBasicMaterial({
    map: tex.dragonEye || null,
    color: 0xffb347
  });
  const eyeHalos = [];
  for (let side = -1; side <= 1; side += 2) {
    const eye = new THREE.Mesh(new THREE.SphereGeometry(0.19, 16, 12), eyeMat);
    eye.scale.set(1.25, 0.62, 0.55);
    eye.position.set(side * 0.36, 0.20, 0.40);
    eye.rotation.y = side * 0.34;
    eye.rotation.z = side * -0.18;
    g.add(eye);

    if (tex.glowSprite) {
      const haloMat = new THREE.SpriteMaterial({
        map: tex.glowSprite,
        color: 0xff5a1f,
        transparent: true,
        opacity: 0.78,
        blending: THREE.AdditiveBlending,
        depthWrite: false
      });
      const halo = new THREE.Sprite(haloMat);
      halo.scale.set(0.88, 0.46, 1);
      halo.position.set(side * 0.38, 0.20, 0.52);
      g.add(halo);
      eyeHalos.push(haloMat);
    }
  }

  // 6. Articulated Lower Jaw + Ivory Fangs + Molten Throat Glow
  const jawGroup = new THREE.Group();
  jawGroup.position.set(0, -0.22, -0.05);
  const jawGeo = new THREE.CylinderGeometry(0.22, 0.46, 0.96, 6);
  jawGeo.rotateX(Math.PI / 2);
  jawGeo.scale(1.0, 0.44, 1.0);
  const jawMesh = new THREE.Mesh(jawGeo, scaleMat);
  jawMesh.position.set(0, -0.06, 0.44);
  jawGroup.add(jawMesh);

  // Upper & lower curved fangs
  for (let side = -1; side <= 1; side += 2) {
    for (let t = 0; t < 3; t++) {
      const upperFang = new THREE.Mesh(new THREE.ConeGeometry(0.036 - t * 0.005, 0.17 - t * 0.02, 6), fangMat);
      upperFang.rotation.x = Math.PI;
      upperFang.position.set(side * (0.24 - t * 0.035), -0.16, 0.78 - t * 0.22);
      g.add(upperFang);

      const lowerFang = new THREE.Mesh(new THREE.ConeGeometry(0.028 - t * 0.004, 0.13 - t * 0.015, 6), fangMat);
      lowerFang.position.set(side * (0.20 - t * 0.03), 0.04, 0.72 - t * 0.20);
      jawGroup.add(lowerFang);
    }
  }

  // Glowing molten furnace throat inside mouth
  const throatMat = new THREE.MeshBasicMaterial({ color: 0xff4500 });
  const throat = new THREE.Mesh(new THREE.SphereGeometry(0.32, 12, 10), throatMat);
  throat.scale.set(1.0, 0.55, 1.2);
  throat.position.set(0, -0.14, 0.22);
  g.add(throat);
  g.add(jawGroup);

  // 7. Sinuous Scaly Neck + Boss Wings Silhouette
  const neckCurve = new THREE.CatmullRomCurve3([
    new THREE.Vector3(0, 0.05, -0.65),
    new THREE.Vector3(0, -0.45, -1.35),
    new THREE.Vector3(0, -1.25, -2.05)
  ]);
  const neck = new THREE.Mesh(new THREE.TubeGeometry(neckCurve, 12, 0.48, 10, false), scaleMat);
  g.add(neck);

  let wingL = null, wingR = null;
  if (isBoss) {
    const wingShape = new THREE.Shape();
    wingShape.moveTo(0, 0);
    wingShape.quadraticCurveTo(1.2, 1.35, 2.55, 1.15);
    wingShape.quadraticCurveTo(1.95, 0.35, 2.15, -0.45);
    wingShape.quadraticCurveTo(1.35, -0.15, 1.25, -0.85);
    wingShape.quadraticCurveTo(0.65, -0.35, 0, -0.65);
    wingShape.closePath();
    const wingGeo = new THREE.ExtrudeGeometry(wingShape, { depth: 0.05, bevelEnabled: true, bevelThickness: 0.02, bevelSize: 0.02, bevelSegments: 1 });
    const wingMat = new THREE.MeshStandardMaterial({
      color: 0x2a0e14,
      map: (tex.dragonScales && tex.dragonScales.map) || null,
      bumpMap: (tex.dragonScales && tex.dragonScales.bumpMap) || null,
      bumpScale: 0.03,
      roughness: 0.94,
      metalness: 0.04,
      envMapIntensity: 0.22,
      side: THREE.DoubleSide
    });
    wingR = new THREE.Mesh(wingGeo, wingMat);
    wingR.position.set(0.48, -0.22, -0.78);
    wingR.rotation.y = -0.32;
    wingL = new THREE.Mesh(wingGeo, wingMat);
    wingL.position.set(-0.48, -0.22, -0.78);
    wingL.rotation.y = Math.PI + 0.32;
    g.add(wingL, wingR);
  }

  g.userData = { scaleMat, eyeMat, eyeHalos, jawGroup, throatMat, wingL, wingR };
  return g;
}

class WorkshopScene3D {
  constructor(THREE, platform, view, engine) {
    this.THREE = THREE;
    this.platform = platform;
    this.view = view;
    this.engine = engine;

    this.station = 'panorama';
    this.time = 0;
    this.shakeTime = 0;
    this.shakeAmp = 0;
    this.flashIntensity = 0;

    // Hammer animation state
    this.hammerAnim = { active: false, t: 0, duration: 0.30, isFrenzy: false, outcome: 'success', hitTriggered: false };
    this.bellAnim = { active: false, t: 0, failed: false };
    this.preheatAnim = { active: false, t: 0 };
    this.bossSlashAnim = { active: false, t: 0, isUltimate: false };

    // 16:9 Landscape Panoramic Workshop camera presets (Steam ForgeTax single-screen framing)
    this.cameraTargets = {
      panorama: { pos: new THREE.Vector3(0.0, 2.26, 3.72), look: new THREE.Vector3(0.0, 1.46, -0.95), fov: 52 },
      relics:   { pos: new THREE.Vector3(1.12, 2.02, 1.52), look: new THREE.Vector3(3.05, 1.88, -1.18), fov: 46 },
      boss:     { pos: new THREE.Vector3(0.0, 2.05, 3.12), look: new THREE.Vector3(0.0, 1.75, -2.55), fov: 52 }
    };
    this.camPos = this.cameraTargets.panorama.pos.clone();
    this.camLook = this.cameraTargets.panorama.look.clone();

    // Dynamic state caches
    this.lastSwordSig = '';
    this.lastAltarSig = '';
    this.lastShopSig = '';
    this.lastRackSig = '';
    this.lastSpareSig = '';
    this.lastBossSwordSig = '';

    // Particle pools
    this.sparks = [];
    this.shatterShards = [];
    this.ambientEmbers = [];
    this.furnaceFlames = [];
    this.furnaceSmoke = [];
    this.dragonSmoke = [];
    this.pickTargets = [];

    this._initRenderer();
    this.tex = createTextureSuite(THREE, platform, this.renderer);
    this._initScene();
    this._initLights();
    this._buildRoomAndProps();
    this._buildAnvilAndHammer();
    this._buildFurnace();
    this._buildAltarAndDragon();
    this._buildRelicMachine();
    this._buildSwordRack();
    this._buildGhostMerchant();
    this._buildBossArena();
    this._buildAmbientEmbers();
    this._initHudOverlay();
  }

  _initRenderer() {
    const THREE = this.THREE;
    const canvas = this.view.canvas;
    this.renderer = new THREE.WebGLRenderer({
      canvas,
      antialias: true,
      alpha: false,
      powerPreference: 'high-performance'
    });
    this.renderer.setSize(this.view.screenW, this.view.screenH, false);
    this.renderer.setPixelRatio(this.view.dpr);
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    if (THREE.ACESFilmicToneMapping) {
      this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
      this.renderer.toneMappingExposure = 1.18;
    }
    if (THREE.sRGBEncoding) {
      this.renderer.outputEncoding = THREE.sRGBEncoding;
    }
    this.renderer.autoClear = false;
  }

  _initScene() {
    const THREE = this.THREE;
    this.scene = new THREE.Scene();
    this.scene.background = new THREE.Color(0x09070b);
    this.scene.fog = new THREE.FogExp2(0x09070b, 0.055);
    if (this.tex && this.tex.envMap) {
      this.scene.environment = this.tex.envMap;
    }

    const aspect = this.view.screenW / Math.max(1, this.view.screenH);
    this.camera = new THREE.PerspectiveCamera(46, aspect, 0.1, 45);
    this.camera.position.copy(this.camPos);
    this.camera.lookAt(this.camLook);
    this.raycaster = new THREE.Raycaster();
  }

  _initLights() {
    const THREE = this.THREE;

    // Moody low dark-blue ambient so shadows stay deep & atmospheric
    this.ambientLight = new THREE.AmbientLight(0x282d3d, 0.42);
    this.scene.add(this.ambientLight);

    this.hemiLight = new THREE.HemisphereLight(0x475569, 0x1c120d, 0.35);
    this.scene.add(this.hemiLight);

    // Focused overhead warm forge key light (casts crisp soft shadows onto anvil & floor)
    this.keyLight = new THREE.SpotLight(0xffdfb0, 2.2, 16, Math.PI * 0.36, 0.55, 1.2);
    this.keyLight.position.set(0.8, 4.8, 2.2);
    this.keyLight.target.position.set(0, 1.0, 0);
    this.keyLight.castShadow = true;
    this.keyLight.shadow.mapSize.width = 512;
    this.keyLight.shadow.mapSize.height = 512;
    this.keyLight.shadow.bias = -0.0005;
    this.scene.add(this.keyLight, this.keyLight.target);

    // Strong flickering furnace hearth light (left)
    this.furnaceLight = new THREE.PointLight(0xff6b1a, 4.6, 11.5, 1.4);
    this.furnaceLight.position.set(-2.55, 1.62, -0.58);
    this.scene.add(this.furnaceLight);

    // Warm front bounce fill for anvil & sword metallic bevels
    this.frontFill = new THREE.PointLight(0xffcfa0, 1.15, 6.5, 1.5);
    this.frontFill.position.set(0.35, 1.48, 1.65);
    this.scene.add(this.frontFill);

    // Impact flash light on anvil strike
    this.impactLight = new THREE.PointLight(0xffd166, 0, 6.0, 1.6);
    this.impactLight.position.set(0, 1.55, 0.62);
    this.scene.add(this.impactLight);

    // Cool steel-blue rim light from upper right so forged metal edges pop
    this.rimLight = new THREE.DirectionalLight(0x60a5fa, 0.65);
    this.rimLight.position.set(4.5, 3.8, -1.5);
    this.scene.add(this.rimLight);

    // Dragon cavern eerie glow behind iron bars
    this.dragonLight = new THREE.PointLight(0xea380c, 2.4, 8.5, 1.5);
    this.dragonLight.position.set(0, 1.75, -3.55);
    this.scene.add(this.dragonLight);

    // Relic vending machine warm museum interior light
    this.relicLight = new THREE.PointLight(0xfde68a, 2.4, 6.8, 1.35);
    this.relicLight.position.set(2.58, 2.02, -0.58);
    this.scene.add(this.relicLight);
  }

  _buildRoomAndProps() {
    const THREE = this.THREE;
    const t = this.tex;

    const wallMat = new THREE.MeshStandardMaterial({
      map: t.masonry.map || null,
      bumpMap: t.masonry.bumpMap || null,
      bumpScale: 0.045,
      roughnessMap: t.masonry.roughnessMap || null,
      roughness: 0.88,
      metalness: 0.06
    });
    const floorMat = new THREE.MeshStandardMaterial({
      color: 0x3b3532,
      map: t.masonry.map || null,
      bumpMap: t.masonry.bumpMap || null,
      bumpScale: 0.03,
      roughness: 0.85,
      metalness: 0.1
    });
    const beamMat = new THREE.MeshStandardMaterial({
      color: 0x3a2518,
      map: t.oakWood.map || null,
      bumpMap: t.oakWood.bumpMap || null,
      bumpScale: 0.02,
      roughness: 0.82
    });
    const ironMat = new THREE.MeshStandardMaterial({
      color: 0x343942,
      map: t.forgedIron.map || null,
      bumpMap: t.forgedIron.bumpMap || null,
      bumpScale: 0.015,
      roughness: 0.42,
      metalness: 0.88
    });

    // Stone floor
    const floor = new THREE.Mesh(new THREE.PlaneGeometry(14, 14), floorMat);
    floor.rotation.x = -Math.PI / 2;
    floor.receiveShadow = true;
    this.scene.add(floor);

    // Back wall flanking the dragon gate (leaving dark cavern opening in center x:-1.2..1.2)
    const backLeft = new THREE.Mesh(new THREE.BoxGeometry(4.6, 5.8, 0.5), wallMat);
    backLeft.position.set(-3.5, 2.9, -3.55);
    backLeft.receiveShadow = true;
    const backRight = new THREE.Mesh(new THREE.BoxGeometry(4.6, 5.8, 0.5), wallMat);
    backRight.position.set(3.5, 2.9, -3.55);
    backRight.receiveShadow = true;
    const backTop = new THREE.Mesh(new THREE.BoxGeometry(2.6, 2.5, 0.5), wallMat);
    backTop.position.set(0, 4.55, -3.55);
    // Deep dark dragon cavern enclosure behind bars
    const cavernMat = new THREE.MeshStandardMaterial({ color: 0x060407, roughness: 0.96 });
    const cavernBack = new THREE.Mesh(new THREE.BoxGeometry(4.6, 4.6, 0.3), cavernMat);
    cavernBack.position.set(0, 2.1, -5.8);
    const cavernSideL = new THREE.Mesh(new THREE.BoxGeometry(0.3, 4.6, 2.8), cavernMat);
    cavernSideL.position.set(-1.35, 2.1, -4.6);
    const cavernSideR = cavernSideL.clone();
    cavernSideR.position.x = 1.35;
    const cavernTop = new THREE.Mesh(new THREE.BoxGeometry(3.0, 0.3, 2.8), cavernMat);
    cavernTop.position.set(0, 3.45, -4.6);
    this.scene.add(backLeft, backRight, backTop, cavernBack, cavernSideL, cavernSideR, cavernTop);

    // Side stone walls
    const leftWall = new THREE.Mesh(new THREE.BoxGeometry(0.5, 5.8, 11), wallMat);
    leftWall.position.set(-5.3, 2.9, 0.5);
    const rightWall = new THREE.Mesh(new THREE.BoxGeometry(0.5, 5.8, 11), wallMat);
    rightWall.position.set(5.3, 2.9, 0.5);
    this.scene.add(leftWall, rightWall);

    // Heavy timber roof beams & vertical corner columns
    for (let z = -3.0; z <= 2.4; z += 2.7) {
      const beam = new THREE.Mesh(new THREE.BoxGeometry(10.8, 0.34, 0.34), beamMat);
      beam.position.set(0, 5.1, z);
      this.scene.add(beam);
    }
    for (let side = -1; side <= 1; side += 2) {
      const pillar = new THREE.Mesh(new THREE.BoxGeometry(0.38, 5.2, 0.38), beamMat);
      pillar.position.set(side * 4.9, 2.6, -3.15);
      this.scene.add(pillar);
    }

    // Iconic 24-Day Contract Calendar pinned to the stone wall behind anvil (homage to ForgeTax!)
    if (t.calendar) {
      const calMesh = new THREE.Mesh(
        new THREE.PlaneGeometry(0.76, 0.96),
        new THREE.MeshStandardMaterial({ map: t.calendar, roughness: 0.85, metalness: 0.02 })
      );
      calMesh.position.set(-1.68, 2.52, -3.26);
      calMesh.rotation.z = 0.03;
      this.scene.add(calMesh);
    }

    // Hanging wrought-iron chains from ceiling beams
    for (let i = 0; i < 3; i++) {
      const cx = i === 0 ? -1.9 : (i === 1 ? 1.85 : -0.6);
      const cz = i === 2 ? -2.4 : -1.5;
      for (let link = 0; link < 7; link++) {
        const torus = new THREE.Mesh(new THREE.TorusGeometry(0.05, 0.012, 6, 12), ironMat);
        torus.position.set(cx, 4.9 - link * 0.09, cz);
        torus.rotation.y = (link % 2) * (Math.PI / 2);
        this.scene.add(torus);
      }
    }

    // Workshop Wall Tool Rack (blacksmith tongs & spare iron blanks on left-back wall)
    const rackBar = new THREE.Mesh(new THREE.BoxGeometry(1.3, 0.08, 0.10), beamMat);
    rackBar.position.set(-1.75, 1.55, -3.24);
    this.scene.add(rackBar);
    for (let i = 0; i < 3; i++) {
      const tong = new THREE.Mesh(new THREE.CylinderGeometry(0.016, 0.022, 0.62, 8), ironMat);
      tong.position.set(-2.1 + i * 0.35, 1.24, -3.20);
      tong.rotation.z = (i - 1) * 0.08;
      this.scene.add(tong);
    }

    // Wooden Quench Water Barrel beside the Anvil
    const barrelPts = [
      new THREE.Vector2(0.24, 0), new THREE.Vector2(0.30, 0.25),
      new THREE.Vector2(0.31, 0.45), new THREE.Vector2(0.28, 0.68)
    ];
    const barrel = new THREE.Mesh(new THREE.LatheGeometry(barrelPts, 16), beamMat);
    barrel.position.set(-1.32, 0, 0.45);
    barrel.castShadow = true;
    const water = new THREE.Mesh(
      new THREE.CircleGeometry(0.26, 16),
      new THREE.MeshStandardMaterial({ color: 0x0f2b38, roughness: 0.08, metalness: 0.4 })
    );
    water.rotation.x = -Math.PI / 2;
    water.position.set(-1.32, 0.62, 0.45);
    const hoop1 = new THREE.Mesh(new THREE.TorusGeometry(0.295, 0.014, 6, 18), ironMat);
    hoop1.rotation.x = Math.PI / 2;
    hoop1.position.set(-1.32, 0.52, 0.45);
    const hoop2 = hoop1.clone();
    hoop2.position.y = 0.18;
    this.scene.add(barrel, water, hoop1, hoop2);
  }

  _buildAnvilAndHammer() {
    const THREE = this.THREE;
    const t = this.tex;
    this.anvilGroup = new THREE.Group();
    this.anvilGroup.position.set(0, 0, 0.52);
    this.scene.add(this.anvilGroup);

    const oakMat = new THREE.MeshStandardMaterial({
      color: 0x5c3a22,
      map: t.oakWood.map || null,
      bumpMap: t.oakWood.bumpMap || null,
      bumpScale: 0.025,
      roughnessMap: t.oakWood.roughnessMap || null,
      roughness: 0.85
    });
    const ironMat = new THREE.MeshStandardMaterial({
      color: 0x5c6473,
      map: t.forgedIron.map || null,
      bumpMap: t.forgedIron.bumpMap || null,
      bumpScale: 0.022,
      roughnessMap: t.forgedIron.roughnessMap || null,
      roughness: 0.36,
      metalness: 0.84
    });
    const faceMat = new THREE.MeshStandardMaterial({
      color: 0x596170,
      map: t.forgedIron.map || null,
      bumpMap: t.forgedIron.bumpMap || null,
      bumpScale: 0.012,
      roughness: 0.24,
      metalness: 0.95
    });

    // 1. Heavy Chamfered Oak Anvil Stump (LatheGeometry)
    const stumpPts = [
      new THREE.Vector2(0.0, 0), new THREE.Vector2(0.58, 0),
      new THREE.Vector2(0.56, 0.12), new THREE.Vector2(0.50, 0.60),
      new THREE.Vector2(0.49, 0.66), new THREE.Vector2(0.46, 0.68),
      new THREE.Vector2(0.0, 0.68)
    ];
    const stump = new THREE.Mesh(new THREE.LatheGeometry(stumpPts, 18), oakMat);
    stump.castShadow = true;
    stump.receiveShadow = true;
    this.anvilGroup.add(stump);

    // Iron binding straps + rivets around stump
    for (let i = 0; i < 2; i++) {
      const y = i === 0 ? 0.56 : 0.20;
      const rad = i === 0 ? 0.505 : 0.545;
      const band = new THREE.Mesh(new THREE.CylinderGeometry(rad, rad + 0.005, 0.065, 18, 1, true), ironMat);
      band.position.y = y;
      this.anvilGroup.add(band);
      for (let r = 0; r < 8; r++) {
        const a = (r / 8) * Math.PI * 2;
        const stud = new THREE.Mesh(new THREE.SphereGeometry(0.016, 6, 6), ironMat);
        stud.position.set(Math.cos(a) * (rad + 0.008), y, Math.sin(a) * (rad + 0.008));
        this.anvilGroup.add(stud);
      }
    }

    // 2. Sculpted London-Pattern Blacksmith Anvil (ExtrudeGeometry side profile + tapered Lathe horn!)
    const anvilShape = new THREE.Shape();
    anvilShape.moveTo(-0.46, 0.0);
    anvilShape.lineTo(0.44, 0.0);
    anvilShape.lineTo(0.40, 0.08);
    anvilShape.quadraticCurveTo(0.22, 0.12, 0.22, 0.25);
    anvilShape.quadraticCurveTo(0.28, 0.34, 0.44, 0.37);
    anvilShape.lineTo(0.44, 0.46);
    anvilShape.lineTo(-0.56, 0.46);
    anvilShape.lineTo(-0.56, 0.37);
    anvilShape.quadraticCurveTo(-0.30, 0.34, -0.24, 0.25);
    anvilShape.quadraticCurveTo(-0.24, 0.12, -0.42, 0.08);
    anvilShape.closePath();

    const anvilGeo = new THREE.ExtrudeGeometry(anvilShape, {
      depth: 0.34,
      bevelEnabled: true,
      bevelThickness: 0.028,
      bevelSize: 0.022,
      bevelSegments: 3
    });
    anvilGeo.translate(0, 0, -0.17);
    const anvilBody = new THREE.Mesh(anvilGeo, ironMat);
    anvilBody.position.y = 0.68;
    anvilBody.castShadow = true;
    anvilBody.receiveShadow = true;
    this.anvilGroup.add(anvilBody);

    // Hardened Polished Top Steel Face Plate + Square Hardy Hole
    const topFace = new THREE.Mesh(new THREE.BoxGeometry(0.98, 0.032, 0.34), faceMat);
    topFace.position.set(-0.06, 1.155, 0);
    topFace.receiveShadow = true;
    this.anvilGroup.add(topFace);

    const hardyHole = new THREE.Mesh(new THREE.BoxGeometry(0.065, 0.036, 0.065), new THREE.MeshBasicMaterial({ color: 0x050507 }));
    hardyHole.position.set(-0.38, 1.156, 0);
    this.anvilGroup.add(hardyHole);

    // Tapered Conical Anvil Horn pointing right (just like ForgeTax!)
    const hornPts = [
      new THREE.Vector2(0.145, 0), new THREE.Vector2(0.115, 0.14),
      new THREE.Vector2(0.072, 0.34), new THREE.Vector2(0.018, 0.56),
      new THREE.Vector2(0.0, 0.58)
    ];
    const hornGeo = new THREE.LatheGeometry(hornPts, 18);
    hornGeo.rotateZ(-Math.PI / 2);
    const horn = new THREE.Mesh(hornGeo, faceMat);
    horn.scale.set(1, 0.78, 0.92);
    horn.position.set(0.42, 1.07, 0);
    horn.castShadow = true;
    this.anvilGroup.add(horn);

    // Invisible spacious hit volume for effortless tap-to-strike
    const anvilHit = new THREE.Mesh(
      new THREE.BoxGeometry(1.75, 1.25, 1.15),
      new THREE.MeshBasicMaterial({ visible: false })
    );
    anvilHit.position.set(0, 1.15, 0);
    anvilHit.userData.pickId = 'anvil';
    this.anvilGroup.add(anvilHit);
    this.pickTargets.push(anvilHit);

    // Sword mount resting directly on the hardened anvil face
    this.anvilSwordMount = new THREE.Group();
    this.anvilSwordMount.position.set(0.02, 1.205, 0.02);
    this.anvilGroup.add(this.anvilSwordMount);

    // 3. Cross-Peen Blacksmith Hammer (right side, matching ForgeTax's wrapped handle!)
    this.hammerPivot = new THREE.Group();
    this.hammerPivot.position.set(1.26, 1.46, 0.22);
    this.anvilGroup.add(this.hammerPivot);

    // Contoured ergonomic oak handle (LatheGeometry)
    const handlePts = [
      new THREE.Vector2(0.032, 0), new THREE.Vector2(0.038, 0.15),
      new THREE.Vector2(0.028, 0.45), new THREE.Vector2(0.032, 0.86)
    ];
    const handle = new THREE.Mesh(new THREE.LatheGeometry(handlePts, 14), oakMat);
    handle.rotation.z = Math.PI / 2;
    handle.position.set(0.05, 0, 0);
    this.hammerPivot.add(handle);

    // Copper/leather grip wrap rings along handle (iconic ForgeTax detail!)
    const copperMat = new THREE.MeshStandardMaterial({ color: 0xb86b35, roughness: 0.36, metalness: 0.78 });
    for (let i = 0; i < 6; i++) {
      const wrap = new THREE.Mesh(new THREE.TorusGeometry(0.037, 0.008, 8, 16), copperMat);
      wrap.rotation.y = Math.PI / 2;
      wrap.position.set(-0.08 - i * 0.048, 0, 0);
      this.hammerPivot.add(wrap);
    }

    // Beveled Forged Steel Hammer Head (flat striking face + tapered cross-peen)
    const headShape = new THREE.Shape();
    headShape.moveTo(-0.14, -0.17);
    headShape.lineTo(0.14, -0.17);
    headShape.lineTo(0.16, -0.02);
    headShape.lineTo(0.11, 0.16);
    headShape.lineTo(0.03, 0.22);
    headShape.lineTo(-0.03, 0.22);
    headShape.lineTo(-0.11, 0.16);
    headShape.lineTo(-0.16, -0.02);
    headShape.closePath();
    const headGeo = new THREE.ExtrudeGeometry(headShape, {
      depth: 0.24,
      bevelEnabled: true,
      bevelThickness: 0.024,
      bevelSize: 0.02,
      bevelSegments: 2
    });
    headGeo.center();
    const hammerHead = new THREE.Mesh(headGeo, ironMat);
    hammerHead.position.set(-0.78, 0, 0);
    hammerHead.castShadow = true;
    this.hammerPivot.add(hammerHead);

    // Polished striking face cap
    const strikeCap = new THREE.Mesh(new THREE.BoxGeometry(0.26, 0.04, 0.22), faceMat);
    strikeCap.position.set(-0.78, -0.18, 0);
    this.hammerPivot.add(strikeCap);

    this.hammerPivot.rotation.set(0.12, -0.18, -0.26);
  }

  _buildFurnace() {
    const THREE = this.THREE;
    const t = this.tex;
    this.furnaceGroup = new THREE.Group();
    this.furnaceGroup.position.set(-3.16, 0, -1.16);
    this.furnaceGroup.rotation.y = Math.PI * 0.17;
    this.scene.add(this.furnaceGroup);

    const stoneMat = new THREE.MeshStandardMaterial({
      color: 0x6b584c,
      map: t.masonry.map || null,
      bumpMap: t.masonry.bumpMap || null,
      bumpScale: 0.05,
      roughness: 0.90
    });
    const darkStoneMat = new THREE.MeshStandardMaterial({ color: 0x160f0d, roughness: 0.95 });
    const ironMat = new THREE.MeshStandardMaterial({
      color: 0x262930,
      map: t.forgedIron.map || null,
      roughness: 0.42,
      metalness: 0.88
    });

    // Heavy stone hearth pedestal & hearth shelf
    const base = new THREE.Mesh(new THREE.BoxGeometry(2.15, 0.96, 1.55), stoneMat);
    base.position.set(0, 0.48, 0);
    base.receiveShadow = true;
    this.furnaceGroup.add(base);

    const ledge = new THREE.Mesh(new THREE.BoxGeometry(2.30, 0.14, 1.72), stoneMat);
    ledge.position.set(0, 0.98, 0.06);
    this.furnaceGroup.add(ledge);

    // Side walls & back of firebox
    const backWall = new THREE.Mesh(new THREE.BoxGeometry(2.15, 2.25, 0.38), darkStoneMat);
    backWall.position.set(0, 2.1, -0.58);
    const sideL = new THREE.Mesh(new THREE.BoxGeometry(0.42, 1.8, 1.48), stoneMat);
    sideL.position.set(-0.88, 1.88, 0);
    const sideR = sideL.clone();
    sideR.position.x = 0.88;
    const chimney = new THREE.Mesh(new THREE.BoxGeometry(1.75, 2.2, 1.32), stoneMat);
    chimney.position.set(0, 3.65, -0.05);
    this.furnaceGroup.add(backWall, sideL, sideR, chimney);

    // Sculpted Radial Stone Archway (9 individual voussoir wedge stones — just like ForgeTax!)
    const archCount = 9;
    for (let i = 0; i < archCount; i++) {
      const a = Math.PI * (0.06 + (i / (archCount - 1)) * 0.88);
      const isKey = i === 4;
      const block = new THREE.Mesh(
        new THREE.BoxGeometry(isKey ? 0.30 : 0.25, isKey ? 0.38 : 0.30, 0.42),
        stoneMat
      );
      block.position.set(Math.cos(a) * 0.78, 1.56 + Math.sin(a) * 0.72, 0.56);
      block.rotation.z = a - Math.PI / 2;
      this.furnaceGroup.add(block);
    }

    // Wrought-iron vertical grate bars across firebox mouth
    const grateRail = new THREE.Mesh(new THREE.BoxGeometry(1.42, 0.05, 0.05), ironMat);
    grateRail.position.set(0, 1.24, 0.62);
    this.furnaceGroup.add(grateRail);
    for (let i = -3; i <= 3; i++) {
      const bar = new THREE.Mesh(new THREE.CylinderGeometry(0.022, 0.022, 0.38, 8), ironMat);
      bar.position.set(i * 0.20, 1.22, 0.62);
      this.furnaceGroup.add(bar);
    }

    // Glowing Molten Coal Bed (jagged irregular coal chunks + lava base)
    const lavaBase = new THREE.Mesh(
      new THREE.BoxGeometry(1.38, 0.14, 1.05),
      new THREE.MeshStandardMaterial({ color: 0x7c1d05, emissive: 0xd93800, emissiveIntensity: 0.85, roughness: 0.8 })
    );
    lavaBase.position.set(0, 1.12, 0.04);
    this.furnaceGroup.add(lavaBase);

    this.coalMeshes = [];
    for (let i = 0; i < 20; i++) {
      const coal = new THREE.Mesh(
        new THREE.DodecahedronGeometry(0.09 + (i % 4) * 0.028, 0),
        new THREE.MeshStandardMaterial({
          color: 0x140b09,
          emissive: i % 2 === 0 ? 0xd93800 : 0x991b00,
          emissiveIntensity: 0.35 + (i % 3) * 0.22,
          roughness: 0.92
        })
      );
      coal.scale.set(1.2, 0.75, 1.0);
      coal.position.set(-0.52 + (i % 5) * 0.26 + ((i % 2) * 0.06), 1.18 + (i % 3) * 0.035, -0.28 + Math.floor(i / 5) * 0.22);
      coal.rotation.set(i * 0.7, i * 1.1, i * 0.4);
      this.furnaceGroup.add(coal);
      this.coalMeshes.push(coal);
    }

    // Multi-Layered Additive-Blended Animated Fire Sprites (ZERO solid yellow cones!)
    if (t.fireSprite) {
      for (let i = 0; i < 14; i++) {
        const isCore = i < 6;
        const mat = new THREE.SpriteMaterial({
          map: t.fireSprite,
          color: isCore ? 0xff9f2e : 0xd93200,
          transparent: true,
          opacity: isCore ? 0.36 : 0.25,
          blending: THREE.AdditiveBlending,
          depthWrite: false
        });
        const sp = new THREE.Sprite(mat);
        const bx = -0.45 + (i % 7) * 0.15;
        const bz = -0.18 + Math.floor(i / 7) * 0.34;
        const baseScale = isCore ? 0.52 : 0.72;
        sp.position.set(bx, 1.38 + (i % 3) * 0.14, bz);
        sp.scale.set(baseScale, baseScale * 1.35, 1);
        this.furnaceGroup.add(sp);
        this.furnaceFlames.push({
          sprite: sp,
          baseX: bx,
          baseY: 1.36 + (i % 3) * 0.12,
          baseZ: bz,
          baseScale,
          phase: i * 1.37,
          speed: 3.4 + (i % 4) * 1.1
        });
      }
    }

    // Soft Volumetric Furnace Hearth Glow Halo
    if (t.glowSprite) {
      this.furnaceHalo = new THREE.Sprite(new THREE.SpriteMaterial({
        map: t.glowSprite,
        color: 0xea580c,
        transparent: true,
        opacity: 0.28,
        blending: THREE.AdditiveBlending,
        depthWrite: false
      }));
      this.furnaceHalo.position.set(0, 1.48, 0.25);
      this.furnaceHalo.scale.set(2.3, 1.8, 1);
      this.furnaceGroup.add(this.furnaceHalo);
    }

    // Rising Furnace Smoke Wisps
    if (t.smokeSprite) {
      for (let i = 0; i < 6; i++) {
        const sm = new THREE.Sprite(new THREE.SpriteMaterial({
          map: t.smokeSprite,
          color: 0x3b3330,
          transparent: true,
          opacity: 0.22,
          depthWrite: false
        }));
        sm.position.set(-0.2 + (i % 3) * 0.2, 1.8 + i * 0.18, 0.1);
        sm.scale.set(0.6, 0.6, 1);
        this.furnaceGroup.add(sm);
        this.furnaceSmoke.push({ sprite: sm, life: i / 6, xOff: -0.25 + (i % 3) * 0.25 });
      }
    }

    // Preheating sword mount inside the furnace mouth
    this.furnaceSwordMount = new THREE.Group();
    this.furnaceSwordMount.position.set(0.05, 1.32, 0.38);
    this.furnaceSwordMount.rotation.set(0.08, Math.PI * 0.5, 0);
    this.furnaceSwordMount.visible = false;
    this.furnaceGroup.add(this.furnaceSwordMount);

    // Raycast hit volume for furnace
    const furnaceHit = new THREE.Mesh(
      new THREE.BoxGeometry(2.1, 2.2, 1.7),
      new THREE.MeshBasicMaterial({ visible: false })
    );
    furnaceHit.position.set(0, 1.5, 0);
    furnaceHit.userData.pickId = 'furnace';
    this.furnaceGroup.add(furnaceHit);
    this.pickTargets.push(furnaceHit);
  }

  _buildAltarAndDragon() {
    const THREE = this.THREE;
    const t = this.tex;
    this.altarGroup = new THREE.Group();
    this.altarGroup.position.set(0, 0, -2.55);
    this.scene.add(this.altarGroup);

    const stoneMat = new THREE.MeshStandardMaterial({
      color: 0x4b433f,
      map: t.masonry.map || null,
      bumpMap: t.masonry.bumpMap || null,
      bumpScale: 0.035,
      roughness: 0.86
    });
    const darkWoodMat = new THREE.MeshStandardMaterial({
      color: 0x261a14,
      map: t.oakWood.map || null,
      bumpMap: t.oakWood.bumpMap || null,
      bumpScale: 0.02,
      roughness: 0.72
    });
    const ironMat = new THREE.MeshStandardMaterial({
      color: 0x22262e,
      map: t.forgedIron.map || null,
      bumpMap: t.forgedIron.bumpMap || null,
      bumpScale: 0.015,
      roughness: 0.36,
      metalness: 0.90
    });
    const brassMat = new THREE.MeshStandardMaterial({
      color: 0xdcb45c,
      map: t.brass.map || null,
      bumpMap: t.brass.bumpMap || null,
      bumpScale: 0.008,
      roughness: 0.22,
      metalness: 0.94
    });

    // 1. Stepped Stone Tribute Counter & Crimson-Gold Cloth Runner
    const plinth = new THREE.Mesh(new THREE.BoxGeometry(2.65, 0.16, 1.38), stoneMat);
    plinth.position.set(0, 0.08, 0.28);
    const body = new THREE.Mesh(new THREE.BoxGeometry(2.40, 0.78, 1.18), stoneMat);
    body.position.set(0, 0.55, 0.28);
    const counterTop = new THREE.Mesh(new THREE.BoxGeometry(2.58, 0.12, 1.34), darkWoodMat);
    counterTop.position.set(0, 1.00, 0.28);
    counterTop.receiveShadow = true;
    this.altarGroup.add(plinth, body, counterTop);

    // Woven crimson-and-gold cloth runner on counter
    const cloth = new THREE.Mesh(
      new THREE.BoxGeometry(1.68, 0.018, 1.12),
      new THREE.MeshStandardMaterial({
        map: t.altarCloth || null,
        color: 0xc93545,
        roughness: 0.82,
        metalness: 0.08
      })
    );
    cloth.position.set(-0.08, 1.07, 0.28);
    this.altarGroup.add(cloth);

    this.altarSwordsMount = new THREE.Group();
    this.altarSwordsMount.position.set(-0.10, 1.12, 0.32);
    this.altarGroup.add(this.altarSwordsMount);

    const altarHit = new THREE.Mesh(
      new THREE.BoxGeometry(2.1, 0.85, 1.3),
      new THREE.MeshBasicMaterial({ visible: false })
    );
    altarHit.position.set(-0.15, 1.25, 0.28);
    altarHit.userData.pickId = 'altar';
    this.altarGroup.add(altarHit);
    this.pickTargets.push(altarHit);

    // 2. Authentic Brass Tribute Desk Bell (LatheGeometry dome + dark base + push button — ForgeTax signature!)
    this.bellPivot = new THREE.Group();
    this.bellPivot.position.set(0.96, 1.06, 0.62);
    this.altarGroup.add(this.bellPivot);

    const bellBase = new THREE.Mesh(new THREE.CylinderGeometry(0.19, 0.21, 0.05, 24), ironMat);
    bellBase.position.y = 0.025;
    const bellPts = [
      new THREE.Vector2(0.185, 0.04), new THREE.Vector2(0.175, 0.07),
      new THREE.Vector2(0.145, 0.14), new THREE.Vector2(0.085, 0.20),
      new THREE.Vector2(0.035, 0.22), new THREE.Vector2(0.0, 0.22)
    ];
    const bellDome = new THREE.Mesh(new THREE.LatheGeometry(bellPts, 28), brassMat);
    bellDome.castShadow = true;
    const bellKnob = new THREE.Mesh(new THREE.CylinderGeometry(0.032, 0.036, 0.045, 16), ironMat);
    bellKnob.position.y = 0.235;
    this.bellPivot.add(bellBase, bellDome, bellKnob);

    const bellHit = new THREE.Mesh(
      new THREE.SphereGeometry(0.36, 8, 8),
      new THREE.MeshBasicMaterial({ visible: false })
    );
    bellHit.position.y = 0.15;
    bellHit.userData.pickId = 'bell';
    this.bellPivot.add(bellHit);
    this.pickTargets.push(bellHit);

    // 3. Heavy Riveted Iron-Bar Gate (just like ForgeTax's dragon window!)
    for (let side = -1; side <= 1; side += 2) {
      const post = new THREE.Mesh(new THREE.BoxGeometry(0.18, 2.35, 0.18), ironMat);
      post.position.set(side * 1.18, 2.15, -0.45);
      this.altarGroup.add(post);
      // Rivet studs down the iron posts
      for (let r = 0; r < 6; r++) {
        const rivet = new THREE.Mesh(new THREE.SphereGeometry(0.024, 8, 8), new THREE.MeshStandardMaterial({ color: 0x6b7280, roughness: 0.3, metalness: 0.9 }));
        rivet.position.set(side * 1.18, 1.2 + r * 0.36, -0.35);
        this.altarGroup.add(rivet);
      }
    }
    // Stone lintel above iron gate
    const lintel = new THREE.Mesh(new THREE.BoxGeometry(2.65, 0.38, 0.42), stoneMat);
    lintel.position.set(0, 3.35, -0.45);
    this.altarGroup.add(lintel);

    // 6 thick forged vertical iron bars + decorative collars + 2 horizontal crossbars
    for (let i = 0; i < 6; i++) {
      const x = -0.88 + i * 0.352;
      const bar = new THREE.Mesh(new THREE.CylinderGeometry(0.036, 0.036, 2.18, 10), ironMat);
      bar.position.set(x, 2.15, -0.45);
      const collar = new THREE.Mesh(new THREE.CylinderGeometry(0.052, 0.052, 0.14, 10), ironMat);
      collar.position.set(x, 1.72, -0.45);
      this.altarGroup.add(bar, collar);
    }
    for (let h = 0; h < 2; h++) {
      const cross = new THREE.Mesh(new THREE.CylinderGeometry(0.034, 0.034, 2.38, 10), ironMat);
      cross.rotation.z = Math.PI / 2;
      cross.position.set(0, h === 0 ? 1.52 : 2.12, -0.45);
      this.altarGroup.add(cross);
    }

    // 3 Crimson Dragon-Rage Tally Marks on right stone pillar
    this.rageMarks = [];
    for (let r = 0; r < 3; r++) {
      const markMat = new THREE.MeshBasicMaterial({ color: 0x3f1215 });
      const mark = new THREE.Mesh(new THREE.BoxGeometry(0.16, 0.045, 0.02), markMat);
      mark.position.set(1.42, 2.55 - r * 0.24, -0.34);
      mark.rotation.z = -0.32;
      this.altarGroup.add(mark);
      this.rageMarks.push(markMat);
    }

    // 4. Sculpted Menacing 3D Dragon looming in the shadowed cavern behind the bars!
    this.cavernDragon = buildSculptedDragonHead(THREE, t, false);
    this.cavernDragon.scale.setScalar(0.92);
    this.cavernDragon.position.set(0, 2.10, -1.58);
    this.altarGroup.add(this.cavernDragon);

    // Subtle wispy smoke rising from dragon nostrils
    if (t.smokeSprite) {
      for (let i = 0; i < 4; i++) {
        const sm = new THREE.Sprite(new THREE.SpriteMaterial({
          map: t.smokeSprite,
          color: 0x523430,
          transparent: true,
          opacity: 0.25,
          depthWrite: false
        }));
        sm.position.set((i % 2 === 0 ? -0.18 : 0.18), 2.08, -0.78);
        sm.scale.set(0.32, 0.32, 1);
        this.altarGroup.add(sm);
        this.dragonSmoke.push({ sprite: sm, life: i * 0.25, side: i % 2 === 0 ? -1 : 1 });
      }
    }
  }

  _buildRelicMachine() {
    const THREE = this.THREE;
    const t = this.tex;
    this.relicGroup = new THREE.Group();
    this.relicGroup.position.set(3.05, 0, -1.16);
    this.relicGroup.rotation.y = -Math.PI * 0.17;
    this.scene.add(this.relicGroup);

    const oakMat = new THREE.MeshStandardMaterial({
      color: 0x3b2416,
      map: t.oakWood.map || null,
      bumpMap: t.oakWood.bumpMap || null,
      bumpScale: 0.025,
      roughness: 0.78
    });
    const brassMat = new THREE.MeshStandardMaterial({
      color: 0xd9b057,
      map: t.brass.map || null,
      bumpMap: t.brass.bumpMap || null,
      bumpScale: 0.008,
      roughness: 0.26,
      metalness: 0.92
    });
    const ironMat = new THREE.MeshStandardMaterial({
      color: 0x1e232a,
      map: t.forgedIron.map || null,
      roughness: 0.42,
      metalness: 0.85
    });
    const tealBackMat = new THREE.MeshStandardMaterial({
      color: 0x1c2d2e,
      roughness: 0.85,
      metalness: 0.1
    });
    const glassMat = new THREE.MeshStandardMaterial({
      color: 0xe0f2fe,
      transparent: true,
      opacity: 0.16,
      roughness: 0.06,
      metalness: 0.35
    });

    // Lower wooden counter cabinet with brass corner rivets
    const baseCab = new THREE.Mesh(new THREE.BoxGeometry(2.38, 1.05, 1.08), oakMat);
    baseCab.position.set(0, 0.525, 0);
    this.relicGroup.add(baseCab);
    const machineHit = new THREE.Mesh(
      new THREE.BoxGeometry(2.46, 1.15, 1.2),
      new THREE.MeshBasicMaterial({ visible: false })
    );
    machineHit.position.set(0, 0.58, 0.04);
    machineHit.userData.pickId = 'relic_machine';
    this.relicGroup.add(machineHit);
    this.pickTargets.push(machineHit);

    const counterSlab = new THREE.Mesh(new THREE.BoxGeometry(2.48, 0.10, 1.18), ironMat);
    counterSlab.position.set(0, 1.08, 0.03);
    this.relicGroup.add(counterSlab);

    // Physical Sword-Insertion Chute on lower front panel (iconic ForgeTax detail!)
    const chuteFrame = new THREE.Mesh(new THREE.BoxGeometry(0.66, 0.18, 0.14), brassMat);
    chuteFrame.position.set(-0.42, 0.74, 0.55);
    const chuteSlot = new THREE.Mesh(new THREE.BoxGeometry(0.54, 0.06, 0.16), new THREE.MeshBasicMaterial({ color: 0x050507 }));
    chuteSlot.position.set(-0.42, 0.74, 0.56);
    this.relicGroup.add(chuteFrame, chuteSlot);

    // A mini 3D sword half-inserted into the sword-coin slot!
    const coinSword = buildSculptedSword(THREE, t, 1, { scale: 0.36 });
    coinSword.rotation.y = Math.PI / 2;
    coinSword.position.set(-0.42, 0.74, 0.78);
    this.relicGroup.add(coinSword);

    // Brass-framed sword-coin counter plaque
    const plaqueFrame = new THREE.Mesh(new THREE.BoxGeometry(0.68, 0.24, 0.06), brassMat);
    plaqueFrame.position.set(0.45, 0.74, 0.55);
    const plaqueFace = new THREE.Mesh(new THREE.BoxGeometry(0.60, 0.18, 0.07), new THREE.MeshBasicMaterial({ color: 0x090b0f }));
    plaqueFace.position.set(0.45, 0.74, 0.55);
    this.relicGroup.add(plaqueFrame, plaqueFace);

    // Upper Vending Display Case (3 illuminated museum cubbies with warm brass frames!)
    const upperBack = new THREE.Mesh(new THREE.BoxGeometry(2.34, 0.96, 0.12), tealBackMat);
    upperBack.position.set(0, 1.60, -0.34);
    const midHeader = new THREE.Mesh(new THREE.BoxGeometry(2.44, 0.12, 0.96), ironMat);
    midHeader.position.set(0, 2.12, 0);
    this.relicGroup.add(upperBack, midHeader);

    this.shopSlotMounts = [];
    for (let i = 0; i < 3; i++) {
      const sx = -0.74 + i * 0.74;

      // Brass cubby border strips
      const frameL = new THREE.Mesh(new THREE.BoxGeometry(0.032, 0.92, 0.04), brassMat);
      frameL.position.set(sx - 0.33, 1.60, 0.44);
      const frameR = frameL.clone();
      frameR.position.x = sx + 0.33;
      const frameT = new THREE.Mesh(new THREE.BoxGeometry(0.70, 0.032, 0.04), brassMat);
      frameT.position.set(sx, 2.05, 0.44);
      const frameB = frameT.clone();
      frameB.position.y = 1.15;
      this.relicGroup.add(frameL, frameR, frameT, frameB);

      // Warm museum overhead light bar inside each cubby
      const lamp = new THREE.Mesh(
        new THREE.BoxGeometry(0.52, 0.025, 0.12),
        new THREE.MeshBasicMaterial({ color: 0xfff3c4 })
      );
      lamp.position.set(sx, 2.03, 0.12);
      this.relicGroup.add(lamp);

      // Sculpted dark pedestal
      const ped = new THREE.Mesh(new THREE.CylinderGeometry(0.18, 0.22, 0.07, 18), brassMat);
      ped.position.set(sx, 1.17, 0.06);
      this.relicGroup.add(ped);

      // Semi-transparent glass front pane
      const glass = new THREE.Mesh(new THREE.PlaneGeometry(0.64, 0.88), glassMat);
      glass.position.set(sx, 1.60, 0.45);
      this.relicGroup.add(glass);

      const mount = new THREE.Group();
      mount.position.set(sx, 1.48, 0.06);
      this.relicGroup.add(mount);
      this.shopSlotMounts.push(mount);

      const hit = new THREE.Mesh(
        new THREE.BoxGeometry(0.70, 0.96, 0.92),
        new THREE.MeshBasicMaterial({ visible: false })
      );
      hit.position.set(sx, 1.60, 0.06);
      hit.userData.pickId = 'relic_slot_' + i;
      this.relicGroup.add(hit);
      this.pickTargets.push(hit);
    }

    // Top 8-Slot Relic Display Rack (2 tiers of 4 slots)
    const rackBack = new THREE.Mesh(new THREE.BoxGeometry(2.36, 0.92, 0.10), oakMat);
    rackBack.position.set(0, 2.64, -0.30);
    const shelfMid = new THREE.Mesh(new THREE.BoxGeometry(2.36, 0.06, 0.62), oakMat);
    shelfMid.position.set(0, 2.62, -0.02);
    const shelfTop = new THREE.Mesh(new THREE.BoxGeometry(2.44, 0.10, 0.72), brassMat);
    shelfTop.position.set(0, 3.12, -0.02);
    this.relicGroup.add(rackBack, shelfMid, shelfTop);

    this.rackSlotMounts = [];
    for (let i = 0; i < 8; i++) {
      const row = Math.floor(i / 4);
      const col = i % 4;
      const rx = -0.84 + col * 0.56;
      const ry = row === 0 ? 2.74 : 2.26;
      const miniPed = new THREE.Mesh(new THREE.CylinderGeometry(0.11, 0.13, 0.04, 14), brassMat);
      miniPed.position.set(rx, ry - 0.08, 0.02);
      this.relicGroup.add(miniPed);

      const mount = new THREE.Group();
      mount.position.set(rx, ry + 0.08, 0.02);
      mount.scale.setScalar(0.66);
      this.relicGroup.add(mount);
      this.rackSlotMounts.push(mount);
    }
  }

  _buildSwordRack() {
    const THREE = this.THREE;
    const t = this.tex;
    this.swordRackGroup = new THREE.Group();
    this.swordRackGroup.position.set(-1.92, 0, -0.35);
    this.swordRackGroup.rotation.y = 0.28;
    this.scene.add(this.swordRackGroup);

    const oakMat = new THREE.MeshStandardMaterial({
      color: 0x472d1b,
      map: t.oakWood.map || null,
      bumpMap: t.oakWood.bumpMap || null,
      bumpScale: 0.02,
      roughness: 0.82
    });
    const ironMat = new THREE.MeshStandardMaterial({
      color: 0x2d323b,
      map: t.forgedIron.map || null,
      roughness: 0.42,
      metalness: 0.86
    });

    const base = new THREE.Mesh(new THREE.BoxGeometry(0.96, 0.08, 0.42), oakMat);
    base.position.set(0, 0.04, 0);
    base.receiveShadow = true;
    const postL = new THREE.Mesh(new THREE.BoxGeometry(0.08, 0.86, 0.08), oakMat);
    postL.position.set(-0.40, 0.46, -0.10);
    const postR = postL.clone();
    postR.position.x = 0.40;
    const barTop = new THREE.Mesh(new THREE.BoxGeometry(0.92, 0.07, 0.12), oakMat);
    barTop.position.set(0, 0.82, -0.10);
    const ironTrim = new THREE.Mesh(new THREE.BoxGeometry(0.94, 0.025, 0.14), ironMat);
    ironTrim.position.set(0, 0.86, -0.10);
    this.swordRackGroup.add(base, postL, postR, barTop, ironTrim);

    this.spareSwordsMount = new THREE.Group();
    this.swordRackGroup.add(this.spareSwordsMount);
  }

  _buildGhostMerchant() {
    const THREE = this.THREE;
    this.ghostGroup = new THREE.Group();
    this.ghostGroup.position.set(-1.84, 1.38, -2.08);
    this.ghostGroup.rotation.y = 0.36;
    this.ghostGroup.visible = false;
    this.scene.add(this.ghostGroup);

    const cloakMat = new THREE.MeshStandardMaterial({
      color: 0x67e8f9,
      emissive: 0x06b6d4,
      emissiveIntensity: 0.65,
      transparent: true,
      opacity: 0.48,
      roughness: 0.4
    });
    const voidMat = new THREE.MeshBasicMaterial({ color: 0x030712 });
    const brassMat = new THREE.MeshStandardMaterial({ color: 0xfbbf24, roughness: 0.25, metalness: 0.9 });

    // Hooded floating cloak
    const robe = new THREE.Mesh(new THREE.ConeGeometry(0.32, 0.95, 14, 1, true), cloakMat);
    robe.position.y = 0.0;
    const hood = new THREE.Mesh(new THREE.SphereGeometry(0.20, 12, 10), cloakMat);
    hood.position.set(0, 0.56, 0);
    const faceVoid = new THREE.Mesh(new THREE.SphereGeometry(0.14, 10, 8), voidMat);
    faceVoid.position.set(0, 0.55, 0.08);
    this.ghostGroup.add(robe, hood, faceVoid);

    // Floating brass spirit lantern
    const lantern = new THREE.Group();
    lantern.position.set(-0.34, 0.35, 0.14);
    const lFrame = new THREE.Mesh(new THREE.CylinderGeometry(0.07, 0.06, 0.18, 6), brassMat);
    const lCore = new THREE.Mesh(
      new THREE.SphereGeometry(0.055, 10, 8),
      new THREE.MeshBasicMaterial({ color: 0xa5f3fc })
    );
    lantern.add(lFrame, lCore);
    this.ghostGroup.add(lantern);
    this.ghostLantern = lantern;

    this.ghostLight = new THREE.PointLight(0x22d3ee, 1.4, 4.2, 1.6);
    this.ghostLight.position.set(0, 0.45, 0.25);
    this.ghostGroup.add(this.ghostLight);

    const ghostHit = new THREE.Mesh(
      new THREE.BoxGeometry(0.85, 1.35, 0.7),
      new THREE.MeshBasicMaterial({ visible: false })
    );
    ghostHit.position.set(0, 0.25, 0);
    ghostHit.userData.pickId = 'ghost_merchant';
    this.ghostGroup.add(ghostHit);
    this.pickTargets.push(ghostHit);
  }

  _buildBossArena() {
    const THREE = this.THREE;
    const t = this.tex;
    this.bossGroup = new THREE.Group();
    this.bossGroup.visible = false;
    this.scene.add(this.bossGroup);

    // Full Sculpted 3D Boss Dragon (with wings, curved horns, glowing throat!)
    this.bossDragon = buildSculptedDragonHead(THREE, t, true);
    this.bossDragon.scale.setScalar(1.38);
    this.bossDragon.position.set(0, 1.86, -1.65);
    this.bossGroup.add(this.bossDragon);

    // Hitbox for tapping dragon directly
    const bossHit = new THREE.Mesh(
      new THREE.SphereGeometry(2.2, 10, 10),
      new THREE.MeshBasicMaterial({ visible: false })
    );
    bossHit.position.set(0, 1.75, -2.4);
    bossHit.userData.pickId = 'dragon_boss';
    this.bossGroup.add(bossHit);
    this.pickTargets.push(bossHit);

    // First-person foreground hero sword mount
    this.bossSwordPivot = new THREE.Group();
    this.bossSwordPivot.position.set(0.65, 1.25, 1.35);
    this.bossGroup.add(this.bossSwordPivot);

    // Glowing Crescent Slash Arc Trail
    const arcGeo = new THREE.RingGeometry(0.85, 1.08, 28, 1, -Math.PI * 0.35, Math.PI * 0.85);
    this.slashArcMat = new THREE.MeshBasicMaterial({
      color: 0xfef08a,
      transparent: true,
      opacity: 0,
      side: THREE.DoubleSide,
      blending: THREE.AdditiveBlending,
      depthWrite: false
    });
    this.slashArc = new THREE.Mesh(arcGeo, this.slashArcMat);
    this.slashArc.position.set(0, 1.65, -0.55);
    this.bossGroup.add(this.slashArc);
  }

  _buildAmbientEmbers() {
    const THREE = this.THREE;
    if (!this.tex || !this.tex.glowSprite) return;
    for (let i = 0; i < 24; i++) {
      const mat = new THREE.SpriteMaterial({
        map: this.tex.glowSprite,
        color: i % 3 === 0 ? 0xffd166 : 0xff6b1a,
        transparent: true,
        opacity: 0.55,
        blending: THREE.AdditiveBlending,
        depthWrite: false
      });
      const sp = new THREE.Sprite(mat);
      const s = 0.04 + (i % 4) * 0.018;
      sp.scale.set(s, s, 1);
      sp.position.set((Math.random() - 0.5) * 6.5, Math.random() * 3.8, (Math.random() - 0.5) * 5.0);
      this.scene.add(sp);
      this.ambientEmbers.push({
        sprite: sp,
        vy: 0.16 + Math.random() * 0.25,
        phase: Math.random() * Math.PI * 2,
        amp: 0.18 + Math.random() * 0.22
      });
    }
  }

  _initHudOverlay() {
    const THREE = this.THREE;
    this.hudScene = new THREE.Scene();
    this.hudCamera = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 10);
    this.hudTexture = null;
    this.hudQuad = null;
  }

  attachHudCanvas(hudCanvas) {
    const THREE = this.THREE;
    if (!hudCanvas) return;
    if (this.hudTexture) {
      this.hudTexture.dispose();
    }
    this.hudTexture = new THREE.CanvasTexture(hudCanvas);
    this.hudTexture.minFilter = THREE.LinearFilter;
    this.hudTexture.magFilter = THREE.LinearFilter;
    this.hudTexture.generateMipmaps = false;
    if (THREE.sRGBEncoding) {
      this.hudTexture.encoding = THREE.sRGBEncoding;
    }
    if (this.hudQuad) {
      this.hudQuad.material.map = this.hudTexture;
      this.hudQuad.material.needsUpdate = true;
    } else {
      const mat = new THREE.MeshBasicMaterial({
        map: this.hudTexture,
        transparent: true,
        depthTest: false,
        depthWrite: false
      });
      this.hudQuad = new THREE.Mesh(new THREE.PlaneGeometry(2, 2), mat);
      this.hudScene.add(this.hudQuad);
    }
  }

  resize() {
    this.renderer.setSize(this.view.screenW, this.view.screenH, false);
    this.renderer.setPixelRatio(this.view.dpr);
    this.camera.aspect = this.view.screenW / Math.max(1, this.view.screenH);
    this.camera.updateProjectionMatrix();
  }

  markHudDirty() {
    if (this.hudTexture) this.hudTexture.needsUpdate = true;
  }

  setStation(station) {
    const mapped = (station === 'forge' || station === 'furnace' || station === 'altar') ? 'panorama' : station;
    if (this.cameraTargets[mapped]) {
      this.station = mapped;
    }
  }

  snapCamera() {
    const bossActive = !!(this.engine.state.boss && this.engine.state.boss.active);
    const preset = this.cameraTargets[bossActive ? 'boss' : this.station] || this.cameraTargets.panorama;
    this.camPos.copy(preset.pos);
    this.camLook.copy(preset.look);
    this.camera.fov = preset.fov;
    this.camera.position.copy(this.camPos);
    this.camera.lookAt(this.camLook);
    this.camera.updateProjectionMatrix();
  }

  triggerHammerStrike(outcome, isFrenzy) {
    this.hammerAnim = {
      active: true,
      t: 0,
      duration: isFrenzy ? 0.15 : 0.30,
      isFrenzy: !!isFrenzy,
      outcome: outcome || 'success',
      hitTriggered: false
    };
  }

  triggerPreheat() {
    this.preheatAnim = { active: true, t: 0 };
    this._spawnSparks(new this.THREE.Vector3(-2.95, 1.35, -0.55), 22, 0xff922b);
  }

  triggerBellRing(failed) {
    this.bellAnim = { active: true, t: 0, failed: !!failed };
    if (failed) {
      this.shakeTime = 0.55;
      this.shakeAmp = 0.10;
    }
  }

  triggerBossSlash(isUltimate) {
    this.bossSlashAnim = { active: true, t: 0, isUltimate: !!isUltimate };
    this.shakeTime = isUltimate ? 0.45 : 0.22;
    this.shakeAmp = isUltimate ? 0.12 : 0.055;
    this._spawnSparks(
      new this.THREE.Vector3(0, 1.75, -1.55),
      isUltimate ? 44 : 22,
      isUltimate ? 0xfef08a : 0xff6b1a
    );
  }

  _spawnSparks(origin, count, colorHex) {
    const THREE = this.THREE;
    const tex = this.tex && this.tex.sparkSprite;
    for (let i = 0; i < count; i++) {
      const mat = new THREE.SpriteMaterial({
        map: tex || null,
        color: colorHex,
        transparent: true,
        opacity: 1,
        blending: THREE.AdditiveBlending,
        depthWrite: false
      });
      const sp = new THREE.Sprite(mat);
      const sz = 0.08 + Math.random() * 0.10;
      sp.scale.set(sz * 1.9, sz * 0.75, 1);
      sp.position.copy(origin);
      this.scene.add(sp);
      this.sparks.push({
        mesh: sp,
        vel: new THREE.Vector3(
          (Math.random() - 0.5) * 4.8,
          1.4 + Math.random() * 3.6,
          (Math.random() - 0.5) * 4.2
        ),
        life: 0.38 + Math.random() * 0.36,
        maxLife: 0.74
      });
    }
  }

  _spawnShatterShards(origin, colorHex) {
    const THREE = this.THREE;
    for (let i = 0; i < 16; i++) {
      const geo = new THREE.TetrahedronGeometry(0.06 + Math.random() * 0.06, 0);
      const mat = new THREE.MeshStandardMaterial({
        color: colorHex,
        emissive: 0xff4500,
        emissiveIntensity: 0.55,
        roughness: 0.25,
        metalness: 0.9
      });
      const m = new THREE.Mesh(geo, mat);
      m.position.copy(origin).add(new THREE.Vector3((Math.random() - 0.5) * 0.75, 0.05, (Math.random() - 0.5) * 0.2));
      this.scene.add(m);
      this.shatterShards.push({
        mesh: m,
        vel: new THREE.Vector3((Math.random() - 0.5) * 4.4, 1.8 + Math.random() * 3.4, (Math.random() - 0.5) * 3.8),
        rot: new THREE.Vector3(Math.random() * 11, Math.random() * 11, Math.random() * 11),
        life: 0.95 + Math.random() * 0.4
      });
    }
  }

  pickAt(ndcX, ndcY) {
    this.raycaster.setFromCamera({ x: ndcX, y: ndcY }, this.camera);
    const hits = this.raycaster.intersectObjects(this.pickTargets, false);
    if (!hits.length) return null;
    for (let i = 0; i < hits.length; i++) {
      const id = hits[i].object && hits[i].object.userData && hits[i].object.userData.pickId;
      if (id === 'bell') return 'bell';
    }
    for (let i = 0; i < hits.length; i++) {
      const id = hits[i].object && hits[i].object.userData && hits[i].object.userData.pickId;
      if (!id) continue;
      if (id === 'dragon_boss' && (!this.engine.state.boss || !this.engine.state.boss.active)) continue;
      if (id === 'ghost_merchant' && !(this.engine.state.ghostMerchant && this.engine.state.ghostMerchant.active)) continue;
      return id;
    }
    return null;
  }

  _clearGroup(group) {
    while (group.children.length > 0) {
      group.remove(group.children[0]);
    }
  }

  _syncDynamicModels() {
    const THREE = this.THREE;
    const st = this.engine.state;
    const sel = this.engine.getSelectedSword();

    // 1. Sync active sword on Anvil & Furnace
    const swSig = sel ? `${sel.id}:${sel.level}:${sel.preheatLeft}:${this.engine.isFrenzyActiveOn(sel) ? 1 : 0}` : 'none';
    if (swSig !== this.lastSwordSig) {
      this.lastSwordSig = swSig;
      this._clearGroup(this.anvilSwordMount);
      this._clearGroup(this.furnaceSwordMount);
      if (sel) {
        const anvilSw = buildSculptedSword(THREE, this.tex, sel.level, { scale: 0.88 });
        this.anvilSwordMount.add(anvilSw);
        const furnSw = buildSculptedSword(THREE, this.tex, sel.level, { scale: 0.72 });
        this.furnaceSwordMount.add(furnSw);
      }
    }

    // Apply molten heat glow on preheated or frenzy sword
    if (sel && this.anvilSwordMount.children[0]) {
      const ud = this.anvilSwordMount.children[0].userData;
      const isFrenzy = this.engine.isFrenzyActiveOn(sel);
      if (ud && ud.bladeMat) {
        if (isFrenzy) {
          ud.bladeMat.emissive.setHex(0xffb703);
          ud.bladeMat.emissiveIntensity = 1.05 + Math.sin(this.time * 16) * 0.25;
        } else if (sel.preheatLeft > 0) {
          ud.bladeMat.emissive.setHex(0xff5500);
          ud.bladeMat.emissiveIntensity = 0.65 + Math.sin(this.time * 6) * 0.14;
        } else {
          ud.bladeMat.emissive.setHex(ud.basePal.emissive);
          ud.bladeMat.emissiveIntensity = ud.basePal.emIntensity;
        }
      }
    }
    this.furnaceSwordMount.visible = !!(sel && this.preheatAnim.active);

    // 2. Sync Swords physically laid out on Tribute Altar
    const altarSwords = st.swords.filter((s) => s.onAltar);
    const altarSig = altarSwords.map((s) => s.id + ':' + s.level).join(',');
    if (altarSig !== this.lastAltarSig) {
      this.lastAltarSig = altarSig;
      this._clearGroup(this.altarSwordsMount);
      const n = altarSwords.length;
      for (let i = 0; i < n; i++) {
        const sw = buildSculptedSword(THREE, this.tex, altarSwords[i].level, { scale: 0.50 });
        const offsetX = n === 1 ? 0 : (-0.54 + (i / (n - 1)) * 1.08);
        sw.position.set(offsetX, 0, 0);
        sw.rotation.y = Math.PI / 2;
        this.altarSwordsMount.add(sw);
      }
    }

    // 3. Sync 3 Shop Relics in Vending Machine Glass Cubbies
    const shopSig = (st.shopRelics || []).map((r) => r.id + ':' + (r.bought ? 1 : 0)).join(',');
    if (shopSig !== this.lastShopSig) {
      this.lastShopSig = shopSig;
      for (let i = 0; i < 3; i++) {
        const mount = this.shopSlotMounts[i];
        this._clearGroup(mount);
        const slot = st.shopRelics && st.shopRelics[i];
        if (slot && !slot.bought) {
          const def = DATA.RELIC_MAP[slot.id];
          const model = buildRelicModel3D(THREE, this.tex, slot.id, def ? def.rarity : 'common');
          model.scale.setScalar(1.22);
          mount.add(model);
        }
      }
    }

    // 4. Sync 8 Equipped Relics on Upper Display Rack
    const rackSig = (st.relics || []).join(',');
    if (rackSig !== this.lastRackSig) {
      this.lastRackSig = rackSig;
      for (let i = 0; i < 8; i++) {
        const mount = this.rackSlotMounts[i];
        this._clearGroup(mount);
        const rid = st.relics && st.relics[i];
        if (rid) {
          const def = DATA.RELIC_MAP[rid];
          const model = buildRelicModel3D(THREE, this.tex, rid, def ? def.rarity : 'common');
          mount.add(model);
        }
      }
    }

    // 4b. Sync Spare Swords on Physical 3D Sword Rack
    const spares = st.swords.filter((s) => !s.onAltar && (!sel || s.id !== sel.id)).slice(0, 4);
    const spareSig = spares.map((s) => s.id + ':' + s.level).join(',');
    if (spareSig !== this.lastSpareSig && this.spareSwordsMount) {
      this.lastSpareSig = spareSig;
      this._clearGroup(this.spareSwordsMount);
      for (let i = 0; i < spares.length; i++) {
        const sw = buildSculptedSword(THREE, this.tex, spares[i].level, { scale: 0.46 });
        const rx = -0.30 + i * 0.20;
        sw.position.set(rx, 0.56, -0.02);
        sw.rotation.set(0.16, 0, Math.PI / 2);
        this.spareSwordsMount.add(sw);
      }
    }

    // 5. Sync Dragon Boss Mode, Ghost Merchant & Hero Sword
    const bossActive = !!(st.boss && st.boss.active);
    this.bossGroup.visible = bossActive;
    this.anvilGroup.visible = !bossActive;
    if (this.hammerPivot) this.hammerPivot.visible = !bossActive;
    this.altarGroup.visible = !bossActive;
    this.furnaceGroup.visible = !bossActive;
    this.relicGroup.visible = !bossActive;
    if (this.swordRackGroup) this.swordRackGroup.visible = !bossActive;
    if (this.ghostGroup) this.ghostGroup.visible = !bossActive && !!(this.engine.state.ghostMerchant && this.engine.state.ghostMerchant.active);

    if (bossActive) {
      const bSw = st.swords.find((s) => s.id === st.boss.selectedSwordId) || st.swords[0];
      const bSig = bSw ? bSw.id + ':' + bSw.level : 'none';
      if (bSig !== this.lastBossSwordSig) {
        this.lastBossSwordSig = bSig;
        this._clearGroup(this.bossSwordPivot);
        if (bSw) {
          const heroSw = buildSculptedSword(THREE, this.tex, bSw.level, { scale: 1.08 });
          heroSw.rotation.set(0.25, -Math.PI * 0.36, Math.PI * 0.32);
          this.bossSwordPivot.add(heroSw);
        }
      }
    }
  }

  update(dt) {
    this.time += dt;
    this._syncDynamicModels();

    const st = this.engine.state;
    const sel = this.engine.getSelectedSword();
    const isFrenzy = !!(sel && this.engine.isFrenzyActiveOn(sel));
    const bossActive = !!(st.boss && st.boss.active);

    // 1. Smooth Camera Panning + Frenzy Push-In + Shake
    const preset = this.cameraTargets[bossActive ? 'boss' : this.station] || this.cameraTargets.panorama;
    const desiredPos = preset.pos.clone();
    const desiredLook = preset.look.clone();
    if (!bossActive && this.station === 'panorama' && isFrenzy) {
      desiredPos.z -= 0.62;
      desiredPos.y -= 0.18;
      desiredLook.y -= 0.16;
      desiredLook.z += 0.65;
    }
    if (this.ghostGroup && this.ghostGroup.visible) {
      this.ghostGroup.position.y = 1.38 + Math.sin(this.time * 2.2) * 0.08;
      if (this.ghostLantern) this.ghostLantern.position.y = 0.35 + Math.cos(this.time * 3.1) * 0.04;
    }
    const lerpRate = Math.min(1, dt * 6.5);
    this.camPos.lerp(desiredPos, lerpRate);
    this.camLook.lerp(desiredLook, lerpRate);
    this.camera.fov += (preset.fov - this.camera.fov) * lerpRate;
    this.camera.updateProjectionMatrix();

    let sx = 0, sy = 0;
    if (this.shakeTime > 0) {
      this.shakeTime = Math.max(0, this.shakeTime - dt);
      const decay = this.shakeTime * 3.5;
      sx = (Math.random() - 0.5) * this.shakeAmp * Math.min(1, decay);
      sy = (Math.random() - 0.5) * this.shakeAmp * Math.min(1, decay);
    }
    this.camera.position.set(this.camPos.x + sx, this.camPos.y + sy, this.camPos.z);
    this.camera.lookAt(this.camLook);

    // 2. Furnace Flickering Fire Sprites, Glowing Coals & Smoke
    const flicker = 1 + Math.sin(this.time * 13.7) * 0.12 + Math.cos(this.time * 23.1) * 0.08;
    this.furnaceLight.intensity = (isFrenzy ? 5.2 : 3.2) * flicker;
    this.furnaceLight.color.setHex(isFrenzy ? 0xffc83d : 0xff6b1a);

    for (let i = 0; i < this.furnaceFlames.length; i++) {
      const f = this.furnaceFlames[i];
      const wave = Math.sin(this.time * f.speed + f.phase);
      const wave2 = Math.cos(this.time * (f.speed * 0.7) + f.phase);
      f.sprite.position.x = f.baseX + wave2 * 0.05;
      f.sprite.position.y = f.baseY + (wave * 0.5 + 0.5) * 0.16;
      const sc = f.baseScale * (0.86 + wave * 0.16) * (isFrenzy ? 1.2 : 1.0);
      f.sprite.scale.set(sc, sc * (1.35 + wave * 0.2), 1);
      f.sprite.material.color.setHex(isFrenzy ? 0xffe999 : (i < 6 ? 0xffe08a : 0xff6a1a));
    }
    if (this.furnaceHalo) {
      this.furnaceHalo.material.opacity = (0.48 + Math.sin(this.time * 9) * 0.1) * (isFrenzy ? 1.3 : 1.0);
      this.furnaceHalo.material.color.setHex(isFrenzy ? 0xffd166 : 0xff6b1a);
    }
    for (let i = 0; i < this.coalMeshes.length; i++) {
      this.coalMeshes[i].material.emissiveIntensity = 0.75 + Math.sin(this.time * 4.5 + i) * 0.35;
    }
    for (let i = 0; i < this.furnaceSmoke.length; i++) {
      const s = this.furnaceSmoke[i];
      s.life = (s.life + dt * 0.35) % 1;
      s.sprite.position.set(s.xOff + Math.sin(this.time + i) * 0.08, 1.55 + s.life * 1.15, 0.15 + s.life * 0.18);
      const sc = 0.45 + s.life * 0.65;
      s.sprite.scale.set(sc, sc, 1);
      s.sprite.material.opacity = Math.sin(s.life * Math.PI) * 0.22;
    }

    // 3. Hammer Strike Animation (Raise -> Slam -> Sparks -> Recoil)
    if (this.hammerAnim.active) {
      this.hammerAnim.t += dt;
      const p = Math.min(1, this.hammerAnim.t / this.hammerAnim.duration);
      if (p < 0.28) {
        const k = p / 0.28;
        this.hammerPivot.rotation.z = -0.26 - k * 0.72;
      } else if (p < 0.50) {
        const k = (p - 0.28) / 0.22;
        this.hammerPivot.rotation.z = -0.98 + k * 1.48;
      } else {
        if (!this.hammerAnim.hitTriggered) {
          this.hammerAnim.hitTriggered = true;
          this.flashIntensity = this.hammerAnim.outcome === 'great' ? 5.5 : 3.2;
          this.shakeTime = this.hammerAnim.outcome === 'destroy' ? 0.42 : (this.hammerAnim.outcome === 'great' ? 0.24 : 0.12);
          this.shakeAmp = this.hammerAnim.outcome === 'destroy' ? 0.11 : (this.hammerAnim.outcome === 'great' ? 0.065 : 0.03);
          const sparkCol = this.hammerAnim.outcome === 'great' ? 0xfef08a : (this.hammerAnim.outcome === 'destroy' ? 0xf43f5e : (this.hammerAnim.isFrenzy ? 0xffd166 : 0xff8c2b));
          this._spawnSparks(new this.THREE.Vector3(0.08, 1.24, 0.56), this.hammerAnim.outcome === 'great' ? 32 : 18, sparkCol);
          if (this.hammerAnim.outcome === 'destroy') {
            this._spawnShatterShards(new this.THREE.Vector3(0.05, 1.25, 0.52), 0xf43f5e);
          }
        }
        const k = (p - 0.50) / 0.50;
        this.hammerPivot.rotation.z = 0.50 - k * 0.76;
      }
      if (p >= 1) {
        this.hammerAnim.active = false;
        this.hammerPivot.rotation.z = -0.26;
      }
    } else {
      this.hammerPivot.rotation.z = -0.26 + Math.sin(this.time * 2.1) * 0.035;
    }

    if (this.flashIntensity > 0) {
      this.flashIntensity = Math.max(0, this.flashIntensity - dt * 18);
      this.impactLight.intensity = this.flashIntensity;
    }

    // Sword aura spin on anvil
    if (this.anvilSwordMount.children[0]) {
      const aura = this.anvilSwordMount.children[0].userData.auraMesh;
      if (aura) aura.rotation.x += dt * 3.0;
    }

    // 4. Preheat sword plunge animation
    if (this.preheatAnim.active) {
      this.preheatAnim.t += dt;
      const p = Math.min(1, this.preheatAnim.t / 0.72);
      this.furnaceSwordMount.position.z = 0.42 - Math.sin(p * Math.PI) * 0.45;
      if (p >= 1) this.preheatAnim.active = false;
    }

    // 5. Tribute Bell Bounce & Cavern Dragon Breathing + Rage State
    if (this.bellAnim.active) {
      this.bellAnim.t += dt;
      const p = Math.min(1, this.bellAnim.t / 0.65);
      this.bellPivot.position.y = 1.06 + Math.abs(Math.sin(p * Math.PI * 3)) * 0.04 * (1 - p);
      this.bellPivot.rotation.z = Math.sin(p * Math.PI * 6) * 0.14 * (1 - p);
      if (p >= 1) {
        this.bellAnim.active = false;
        this.bellPivot.position.y = 1.06;
        this.bellPivot.rotation.z = 0;
      }
    }

    const rage = st.dragonRage || 0;
    for (let r = 0; r < this.rageMarks.length; r++) {
      this.rageMarks[r].color.setHex(r < rage ? 0xef4444 : 0x3b1214);
    }

    const dEyeCol = rage >= 2 ? 0xff2200 : (rage === 1 ? 0xff5a1f : 0xff9f1c);
    this.dragonLight.color.setHex(dEyeCol);
    this.dragonLight.intensity = 2.2 + rage * 1.1 + Math.sin(this.time * (2.6 + rage)) * 0.55;

    if (this.cavernDragon) {
      this.cavernDragon.position.y = 2.10 + Math.sin(this.time * 1.8) * 0.055;
      this.cavernDragon.rotation.y = Math.sin(this.time * 0.9) * 0.08;
      const ud = this.cavernDragon.userData;
      if (ud.jawGroup) {
        ud.jawGroup.rotation.x = 0.08 + Math.sin(this.time * 1.8) * 0.06 + rage * 0.08;
      }
      if (ud.eyeMat) ud.eyeMat.color.setHex(dEyeCol);
      for (let i = 0; i < ud.eyeHalos.length; i++) {
        ud.eyeHalos[i].color.setHex(dEyeCol);
        ud.eyeHalos[i].opacity = 0.72 + Math.sin(this.time * 5) * 0.14;
      }
    }
    for (let i = 0; i < this.dragonSmoke.length; i++) {
      const ds = this.dragonSmoke[i];
      ds.life = (ds.life + dt * 0.42) % 1;
      ds.sprite.position.set(ds.side * (0.18 + ds.life * 0.16), 2.02 + ds.life * 0.55, -0.78 + ds.life * 0.25);
      const sc = 0.25 + ds.life * 0.45;
      ds.sprite.scale.set(sc, sc, 1);
      ds.sprite.material.opacity = Math.sin(ds.life * Math.PI) * 0.26;
    }

    // 6. Spin Shop & Rack 3D Relic Models Gently
    for (let i = 0; i < this.shopSlotMounts.length; i++) {
      const m = this.shopSlotMounts[i];
      if (m.children[0]) {
        m.children[0].rotation.y += dt * 0.95;
        m.children[0].position.y = Math.sin(this.time * 2.4 + i) * 0.032;
      }
    }
    for (let i = 0; i < this.rackSlotMounts.length; i++) {
      const m = this.rackSlotMounts[i];
      if (m.children[0]) {
        m.children[0].rotation.y += dt * 0.65;
      }
    }

    // 7. Boss Dragon Animation & First-Person Sword Slash
    if (bossActive && this.bossDragon) {
      const bUd = this.bossDragon.userData;
      this.bossDragon.position.y = 1.82 + Math.sin(this.time * 2.4) * 0.14;
      this.bossDragon.rotation.y = Math.sin(this.time * 1.1) * 0.12;
      if (bUd.jawGroup) bUd.jawGroup.rotation.x = 0.22 + Math.sin(this.time * 3.8) * 0.14;
      if (bUd.wingL && bUd.wingR) {
        const flap = Math.sin(this.time * 3.4) * 0.28;
        bUd.wingL.rotation.y = Math.PI + 0.32 + flap;
        bUd.wingR.rotation.y = -0.32 - flap;
      }

      if (this.bossSlashAnim.active) {
        this.bossSlashAnim.t += dt;
        const p = Math.min(1, this.bossSlashAnim.t / 0.36);
        this.bossSwordPivot.position.set(0.65 - Math.sin(p * Math.PI) * 1.45, 1.25 + Math.sin(p * Math.PI) * 0.28, 1.35 - Math.sin(p * Math.PI) * 0.65);
        this.bossSwordPivot.rotation.z = Math.sin(p * Math.PI) * 1.55;
        this.slashArcMat.opacity = Math.sin(p * Math.PI) * 0.58;
        this.slashArcMat.color.setHex(this.bossSlashAnim.isUltimate ? 0xfef08a : 0x38bdf8);
        this.slashArc.rotation.z = -0.8 + p * 2.2;
        if (bUd.scaleMat) {
          bUd.scaleMat.emissiveIntensity = 0.55 + Math.sin(p * Math.PI) * 2.2;
        }
        if (p >= 1) {
          this.bossSlashAnim.active = false;
          this.slashArcMat.opacity = 0;
          this.bossSwordPivot.position.set(0.65, 1.25, 1.35);
          this.bossSwordPivot.rotation.z = 0;
          if (bUd.scaleMat) bUd.scaleMat.emissiveIntensity = 0.55;
        }
      } else {
        this.bossSwordPivot.position.y = 1.25 + Math.sin(this.time * 2.8) * 0.04;
      }
    }

    // 8. Update Sparks, Shatter Shards & Drifting Ambient Embers
    for (let i = this.sparks.length - 1; i >= 0; i--) {
      const sp = this.sparks[i];
      sp.life -= dt;
      if (sp.life <= 0) {
        this.scene.remove(sp.mesh);
        sp.mesh.material.dispose();
        this.sparks.splice(i, 1);
        continue;
      }
      sp.vel.y -= 9.5 * dt;
      sp.mesh.position.addScaledVector(sp.vel, dt);
      if (sp.mesh.position.y < 0.05) {
        sp.mesh.position.y = 0.05;
        sp.vel.y *= -0.35;
      }
      sp.mesh.material.opacity = Math.max(0, sp.life / sp.maxLife);
    }

    for (let i = this.shatterShards.length - 1; i >= 0; i--) {
      const sh = this.shatterShards[i];
      sh.life -= dt;
      if (sh.life <= 0) {
        this.scene.remove(sh.mesh);
        sh.mesh.geometry.dispose();
        sh.mesh.material.dispose();
        this.shatterShards.splice(i, 1);
        continue;
      }
      sh.vel.y -= 10.5 * dt;
      sh.mesh.position.addScaledVector(sh.vel, dt);
      sh.mesh.rotation.x += sh.rot.x * dt;
      sh.mesh.rotation.y += sh.rot.y * dt;
      if (sh.mesh.position.y < 0.06) {
        sh.mesh.position.y = 0.06;
        sh.vel.y *= -0.25;
      }
    }

    for (let i = 0; i < this.ambientEmbers.length; i++) {
      const em = this.ambientEmbers[i];
      em.sprite.position.y += em.vy * dt;
      em.sprite.position.x += Math.sin(this.time * 1.4 + em.phase) * em.amp * dt;
      if (em.sprite.position.y > 4.2) {
        em.sprite.position.y = 0.25;
      }
    }
  }

  render() {
    this.renderer.clear();
    this.renderer.render(this.scene, this.camera);
    if (this.hudQuad) {
      this.renderer.clearDepth();
      this.renderer.render(this.hudScene, this.hudCamera);
    }
  }
}

module.exports = { WorkshopScene3D };
