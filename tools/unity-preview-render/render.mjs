import * as THREE from './three.module.min.js';
window.__STAGE = 'start';
try {

const params = new URLSearchParams(location.search);
const view = params.get('view') || 'anvil';

const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
renderer.setSize(1280, 720);
renderer.setPixelRatio(1);
renderer.toneMapping = THREE.ACESFilmicToneMapping;
renderer.toneMappingExposure = 1.28;
renderer.shadowMap.enabled = false;
renderer.shadowMap.type = THREE.PCFSoftShadowMap;
document.body.appendChild(renderer.domElement);

const scene = new THREE.Scene();
scene.background = new THREE.Color(0x060404);
scene.fog = new THREE.FogExp2(0x080505, 0.065);

const camera = new THREE.PerspectiveCamera(46, 1280 / 720, 0.05, 50);

const texLoader = new THREE.TextureLoader();
async function loadTex(url, srgb = false, repX = 1, repY = 1, nearest = false) {
  return new Promise((resolve, reject) => {
    texLoader.load(url, t => {
      t.wrapS = t.wrapT = THREE.RepeatWrapping;
      t.repeat.set(repX, repY);
      if (srgb) t.colorSpace = THREE.SRGBColorSpace;
      if (nearest) {
        t.magFilter = THREE.NearestFilter;
        t.minFilter = THREE.NearestFilter;
        t.generateMipmaps = false;
      }
      resolve(t);
    }, undefined, reject);
  });
}

// Load the EXACT Poly Haven CC0 PBR textures from unity-project/Assets/_Project/Textures/
const [
  brickDiff, brickNor, brickRough,
  woodDiff, woodNor, woodRough,
  metalDiff, metalNor, metalRough
] = await Promise.all([
  loadTex('/Textures/brick_albedo.jpg', true, 3.2, 2.0),
  loadTex('/Textures/brick_normal.jpg', false, 3.2, 2.0),
  loadTex('/Textures/brick_roughness.jpg', false, 3.2, 2.0),
  loadTex('/Textures/wood_albedo.jpg', true, 1.8, 1.8),
  loadTex('/Textures/wood_normal.jpg', false, 1.8, 1.8),
  loadTex('/Textures/wood_roughness.jpg', false, 1.8, 1.8),
  loadTex('/Textures/metal_albedo.jpg', true, 1.4, 1.4),
  loadTex('/Textures/metal_normal.jpg', false, 1.4, 1.4),
  loadTex('/Textures/metal_roughness.jpg', false, 1.4, 1.4),
]);

window.__STAGE = 'textures_loaded';
const mats = {
  brick: new THREE.MeshStandardMaterial({
    map: brickDiff, normalMap: brickNor, roughnessMap: brickRough,
    color: new THREE.Color(0x5a463d), roughness: 0.92, metalness: 0.05, normalScale: new THREE.Vector2(1.4, 1.4)
  }),
  wood: new THREE.MeshStandardMaterial({
    map: woodDiff, normalMap: woodNor, roughnessMap: woodRough,
    color: new THREE.Color(0x4c3728), roughness: 0.85, metalness: 0.04, normalScale: new THREE.Vector2(1.1, 1.1)
  }),
  metal: new THREE.MeshStandardMaterial({
    map: metalDiff, normalMap: metalNor, roughnessMap: metalRough,
    color: new THREE.Color(0x52565e), roughness: 0.52, metalness: 0.58, normalScale: new THREE.Vector2(0.9, 0.9)
  }),
  blade: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0xd0d8e4), roughness: 0.28, metalness: 0.72
  }),
  brass: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0xd9a844), roughness: 0.26, metalness: 0.68
  }),
  iron: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0x7a8088), roughness: 0.42, metalness: 0.7
  }),
  steel: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0xb8c0cc), roughness: 0.32, metalness: 0.75
  }),
  dark_iron: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0x2a2c32), roughness: 0.48, metalness: 0.7
  }),
  rust: new THREE.MeshStandardMaterial({ color: new THREE.Color(0x8c4824), roughness: 0.62, metalness: 0.45 }),
  silver: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0xe8eef8), roughness: 0.18, metalness: 0.88
  }),
  oak: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0xc49a5a), roughness: 0.78, metalness: 0.02
  }),
  dark_wood: new THREE.MeshStandardMaterial({
    map: woodDiff, normalMap: woodNor, roughnessMap: woodRough,
    color: new THREE.Color(0x3a2414), roughness: 0.88, metalness: 0.02
  }),
  grip: new THREE.MeshStandardMaterial({ color: new THREE.Color(0x47301c), roughness: 0.8, metalness: 0.0 }),
  wrap_red: new THREE.MeshStandardMaterial({ color: new THREE.Color(0x8c2018), roughness: 0.7, metalness: 0.0 }),
  gold: new THREE.MeshStandardMaterial({ color: new THREE.Color(0xf2c238), roughness: 0.22, metalness: 0.92 }),
  stone: new THREE.MeshStandardMaterial({ color: new THREE.Color(0x808084), roughness: 0.9, metalness: 0.05 }),
  coral: new THREE.MeshStandardMaterial({ color: new THREE.Color(0xe03848), roughness: 0.55, metalness: 0.05 }),
  ivory: new THREE.MeshStandardMaterial({ color: new THREE.Color(0xede3cc), roughness: 0.42, metalness: 0.05 }),
  teal: new THREE.MeshStandardMaterial({ color: new THREE.Color(0x1f7a8c), roughness: 0.32, metalness: 0.45 }),
  cyan: new THREE.MeshStandardMaterial({ color: new THREE.Color(0x40e6fa), emissive: new THREE.Color(0x1aa0b8), emissiveIntensity: 0.6, roughness: 0.28, metalness: 0.2 }),
  green: new THREE.MeshStandardMaterial({ color: new THREE.Color(0x388433), roughness: 0.7, metalness: 0.0 }),
  kelp: new THREE.MeshStandardMaterial({ color: new THREE.Color(0x296629), roughness: 0.78, metalness: 0.0 }),
  pink: new THREE.MeshStandardMaterial({ color: new THREE.Color(0xd96b8c), roughness: 0.5, metalness: 0.05 }),
  fish: new THREE.MeshStandardMaterial({ color: new THREE.Color(0x6b8cad), roughness: 0.38, metalness: 0.4 }),
  orange: new THREE.MeshStandardMaterial({ color: new THREE.Color(0xe07a1e), roughness: 0.5, metalness: 0.05 }),
  crystal: new THREE.MeshStandardMaterial({ color: new THREE.Color(0x4dc7fa), emissive: new THREE.Color(0x2080c0), emissiveIntensity: 0.7, roughness: 0.15, metalness: 0.15 }),
  navy: new THREE.MeshStandardMaterial({ color: new THREE.Color(0x1a244f), roughness: 0.4, metalness: 0.45 }),
  banner_blue: new THREE.MeshStandardMaterial({ color: new THREE.Color(0x2e52b8), roughness: 0.6, metalness: 0.05 }),
  roof_red: new THREE.MeshStandardMaterial({ color: new THREE.Color(0xb82919), roughness: 0.7, metalness: 0.0 }),
  bone: new THREE.MeshStandardMaterial({ color: new THREE.Color(0xe6dbc0), roughness: 0.55, metalness: 0.05 }),
  yellow: new THREE.MeshStandardMaterial({ color: new THREE.Color(0xf2c726), roughness: 0.4, metalness: 0.2 }),
  ember: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0xff4a0a), emissive: new THREE.Color(0xff3800), emissiveIntensity: 3.0, roughness: 0.6
  }),
  ghost: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0x9bd7f2), emissive: new THREE.Color(0x3a7ca5), emissiveIntensity: 0.85,
    transparent: true, opacity: 0.72, roughness: 0.4, side: THREE.DoubleSide
  })
};

// Lightweight exact OBJ loader preserving material groups (usemtl)
async function loadOBJ(url, overrideMats = {}) {
  const text = await (await fetch(url)).text();
  const vs = [[0,0,0]], vts = [[0,0]], vns = [[0,0,1]];
  const groups = new Map();
  let curMat = 'metal';
  const ensure = (m) => { if (!groups.has(m)) groups.set(m, { pos: [], uv: [], nor: [] }); return groups.get(m); };

  for (const raw of text.split('\n')) {
    const line = raw.trim();
    if (!line || line.startsWith('#')) continue;
    const p = line.split(/\s+/);
    if (p[0] === 'v') vs.push([+p[1], +p[2], +p[3]]);
    else if (p[0] === 'vt') vts.push([+p[1], +p[2]]);
    else if (p[0] === 'vn') vns.push([+p[1], +p[2], +p[3]]);
    else if (p[0] === 'usemtl') curMat = p[1];
    else if (p[0] === 'f') {
      const g = ensure(curMat);
      for (let k = 1; k <= 3; k++) {
        const [vi, ti, ni] = p[k].split('/').map(Number);
        const v = vs[vi], t = vts[ti] || [0,0], n = vns[ni] || [0,1,0];
        g.pos.push(v[0], v[1], v[2]);
        g.uv.push(t[0], t[1]);
        g.nor.push(n[0], n[1], n[2]);
      }
    }
  }

  const root = new THREE.Group();
  for (const [mName, g] of groups.entries()) {
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.Float32BufferAttribute(g.pos, 3));
    geo.setAttribute('uv', new THREE.Float32BufferAttribute(g.uv, 2));
    geo.setAttribute('normal', new THREE.Float32BufferAttribute(g.nor, 3));
    const mat = overrideMats[mName] || mats[mName] || mats.metal;
    const mesh = new THREE.Mesh(geo, mat);
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    root.add(mesh);
  }
  return root;
}

// Helper: Canvas texture for diegetic boards (Wall Probability Board, 24-Day Calendar, Dragon Eye, Claw Marks, Vending Labels)
function makeCanvasTex(w, h, drawFn) {
  const c = document.createElement('canvas');
  c.width = w; c.height = h;
  const ctx = c.getContext('2d');
  drawFn(ctx, w, h);
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

// Room enclosure (back wall + floor)
const backWall = new THREE.Mesh(new THREE.PlaneGeometry(14, 6), mats.brick);
backWall.position.set(0, 2.2, -1.55);
backWall.receiveShadow = true;
scene.add(backWall);

const floorMat = mats.brick.clone();
const floor = new THREE.Mesh(new THREE.PlaneGeometry(14, 10), floorMat);
floor.rotation.x = -Math.PI / 2;
floor.position.set(0, 0, 1.5);
floor.receiveShadow = true;
scene.add(floor);

// Warm ambient dungeon bounce
scene.add(new THREE.AmbientLight(0x3a2820, 1.35));
scene.add(new THREE.HemisphereLight(0xffcf9a, 0x261a16, 1.25));

if (view === 'anvil') {
  // === VIEW 1: ANVIL FORGING STATION (matches Steam ForgeTax ft-2!) ===
  // High angled view so sword broad face (XZ) reads like Steam ft-2 / ft-5
  // ForgeTax ft-2 framing: eye-level/slightly high, wall + calendar + board + anvil lower half
  // Higher 3/4 view so a flat-on-anvil sword shows its broad painted face (ft-2).
  // Eye-level first-person framing matching ft-2 / earlier v4 (NOT steep top-down).
  camera.position.set(0.18, 1.85, 3.15);
  camera.lookAt(0.12, 1.30, -0.25);

  const keyLight = new THREE.PointLight(0xffa458, 5.2, 8.5, 1.5);
  keyLight.position.set(-0.9, 2.35, 1.3);
  keyLight.castShadow = true;
  scene.add(keyLight);

  const rimLight = new THREE.PointLight(0xff521b, 3.8, 7.0, 1.6);
  rimLight.position.set(-2.3, 1.4, -0.2);
  scene.add(rimLight);

  const anvilSpec = new THREE.PointLight(0xffd2a0, 7.5, 5.5, 1.4);
  anvilSpec.position.set(0.35, 2.05, 1.15);
  scene.add(anvilSpec);
  const coolFill = new THREE.PointLight(0x88a4cc, 3.2, 7.0, 1.6);
  coolFill.position.set(1.8, 2.1, 1.5);
  scene.add(coolFill);

  const swordForm = params.get('sword') || 'decent_iron_sword';
  const [anvilObj, hammerObj, furnaceObj] = await Promise.all([
    loadOBJ('/Models/Anvil.obj'),
    loadOBJ('/Models/Hammer.obj'),
    loadOBJ('/Models/Furnace.obj')
  ]);

  anvilObj.position.set(0.0, 0.0, 0.0);
  anvilObj.scale.setScalar(1.08);
  scene.add(anvilObj);
  // Left pale striped shelf object in v5 was the furnace — keep it off-frame (not added below).
  // Do NOT darken anvil/stump materials; restore lit dark metal/wood like ft-2 / v5.
  // Furnace mesh omitted, but restore its warm bounce with fill lights (v5 brightness).
  const forgeFillA = new THREE.PointLight(0xff7a28, 8.5, 8.0, 1.25);
  forgeFillA.position.set(-2.55, 1.55, -0.55);
  scene.add(forgeFillA);
  const forgeFillB = new THREE.PointLight(0xffa050, 6.2, 7.0, 1.3);
  forgeFillB.position.set(-1.6, 2.05, 0.35);
  scene.add(forgeFillB);
  const forgeFillC = new THREE.PointLight(0xffc080, 5.0, 6.0, 1.35);
  forgeFillC.position.set(-0.55, 1.75, 0.95);
  scene.add(forgeFillC);
  const forgeFillAnvil = new THREE.PointLight(0xffd0a0, 3.8, 4.2, 1.4);
  forgeFillAnvil.position.set(0.15, 2.15, 0.85);
  scene.add(forgeFillAnvil);
  // Slightly lift shared metal/wood so stump/anvil read like v5 (no silhouette crush)
  anvilObj.traverse((ch) => {
    if (!ch.isMesh || !ch.material) return;
    const mats = Array.isArray(ch.material) ? ch.material : [ch.material];
    mats.forEach((m) => {
      if (!m || !m.color) return;
      m.color = m.color.clone().multiplyScalar(1.85);
      if (m.roughness != null) m.roughness = Math.min(0.92, (m.roughness ?? 0.8) * 0.9);
      if (m.metalness != null) m.metalness = Math.min(0.55, (m.metalness ?? 0.2) + 0.08);
      if (typeof m.roughness === 'number') m.roughness = Math.min(0.92, m.roughness + 0.04);
      m.needsUpdate = true;
    });
  });


  // Painted 2D sword sprite laid flat on the anvil (matches original ForgeTax look).
  // Texture is tip-up; we rotate so tip points +X (right), grip -X (left), broad face up.
  // Painted sprite on anvil: tip-up PNG rotated so tip=right/grip=left, plane nearly flat
  // but tipped toward camera enough that eye-level framing still shows the broad face (ft-2).
  const swordTex = await loadTex('/Textures/Swords/' + swordForm + '.png', true, 1, 1, false);
  swordTex.wrapS = swordTex.wrapT = THREE.ClampToEdgeWrapping;
  swordTex.center.set(0.5, 0.5);
  swordTex.rotation = -Math.PI / 2; // tip-up PNG -> tip toward +X on PlaneGeometry(len, wid)
  swordTex.needsUpdate = true;
  const swordMat = new THREE.MeshBasicMaterial({
    map: swordTex, transparent: true, alphaTest: 0.08, side: THREE.DoubleSide, depthWrite: false
  });
  // Wide forms (coffin/citadel/tree) need a broader plane so painted width isn't letterboxed.
  const wideForms = /coffin|tombstone|citadel|fortress|yggdrasil|tree_that|graveyard|uprooted|gears_of_ruin|continent|mountain/;
  const midForms = /coral|jaw|scythe|whale|kraken|gate_torn|double_plated/;
  let bladeLen = 1.90;
  let bladeWid = 0.62;
  if (wideForms.test(swordForm)) { bladeLen = 1.92; bladeWid = 0.90; }
  else if (midForms.test(swordForm)) { bladeLen = 1.96; bladeWid = 1.02; }
  else if (/iron_sword|worn_sword|refined_sword|biting_blade|angry_hunk|awakening_blade/.test(swordForm)) {
    bladeLen = 1.88; bladeWid = 0.86;
  }
  const swordGeo = new THREE.PlaneGeometry(bladeLen, bladeWid);
  const swordObj = new THREE.Mesh(swordGeo, swordMat);
  // More tip-toward-camera so eye-level framing still reads the broad painted face (ft-2).
  swordObj.rotation.x = -Math.PI / 2 + 0.48;
  swordObj.rotation.z = -0.08;
  const anvilTopY = 1.24;
  swordObj.position.set(0.02, anvilTopY + 0.06, 0.12);
  scene.add(swordObj);

  if (params.get('rainbow') === '1') {
    // Pre-baked broad diagonal rainbow clipped to coral blade core (ft-5)
    const cols = [0xff66cc, 0x66ffcc, 0xffee66, 0x88aaff, 0xff8844];
    cols.forEach((c, i) => {
      const L = new THREE.PointLight(c, 1.15, 2.5, 1.4);
      L.position.set(-0.25 + i * 0.2, 1.5 + (i % 2) * 0.08, 0.55);
      scene.add(L);
    });
    try {
      const rainTex = await loadTex('/Textures/Swords/' + swordForm + '_rainbow.png', true, 1, 1, false);
      rainTex.wrapS = rainTex.wrapT = THREE.ClampToEdgeWrapping;
      rainTex.center.set(0.5, 0.5);
      rainTex.rotation = -Math.PI / 2;
      rainTex.needsUpdate = true;
      swordMat.map = rainTex;
      swordMat.needsUpdate = true;
      window.__RAINBOW = 'baked';
    } catch (e) {
      console.warn('rainbow bake missing', e);
      window.__RAINBOW = 'missing';
    }
    const greatTex = makeCanvasTex(640, 160, (gctx, w, h) => {
      gctx.clearRect(0, 0, w, h);
      gctx.textAlign = 'center';
      gctx.textBaseline = 'middle';
      gctx.font = 'bold 78px sans-serif';
      gctx.strokeStyle = 'rgba(40,20,60,0.55)';
      gctx.lineWidth = 10;
      gctx.strokeText('GREAT / 2.5x', w / 2, h / 2);
      gctx.fillStyle = '#f4e8ff';
      gctx.fillText('GREAT / 2.5x', w / 2, h / 2);
    });
    const greatLabel = new THREE.Mesh(
      new THREE.PlaneGeometry(1.15, 0.28),
      new THREE.MeshBasicMaterial({ map: greatTex, transparent: true, depthWrite: false, side: THREE.DoubleSide })
    );
    greatLabel.position.set(0.02, 1.58, 0.55);
    greatLabel.rotation.x = -0.15;
    scene.add(greatLabel);
  }

  // Full angled mallet resting at right rear of anvil (ft-2) — completely inside frame, not touching sword
  hammerObj.position.set(1.34, 1.42, 0.18);
  hammerObj.rotation.set(0.16, -0.42, -0.46);
  hammerObj.scale.setScalar(1.38);
  scene.add(hammerObj);

  // Pale striped left-edge object in v5 was this furnace shelf — omit from scene (ft-2 left is clean).
  furnaceObj.position.set(-4.8, 0.05, -1.35);
  furnaceObj.rotation.y = 0.55;
  furnaceObj.scale.setScalar(1.0);
  scene.add(furnaceObj);

  // Wall-mounted Probability Blackboard (exact Steam ForgeTax ft-2 layout in Chinese!)
  // Wall probability board matching ft-2: TRIBUTE VALUE / GREAT +2 / value·2.5x / thin bottom glow
  const boardTex = makeCanvasTex(1024, 540, (ctx, w, h) => {
    // Dark translucent brown panel
    ctx.fillStyle = '#1a120e';
    ctx.fillRect(0, 0, w, h);
    ctx.fillStyle = 'rgba(42, 28, 20, 0.92)';
    ctx.fillRect(8, 8, w - 16, h - 16);
    // subtle bevel
    ctx.strokeStyle = 'rgba(90, 70, 50, 0.7)';
    ctx.lineWidth = 4;
    ctx.strokeRect(6, 6, w - 12, h - 12);

    const formLabel = (params.get('label') || '还算好用的铁剑');
    const formLevel = (params.get('level') || '+12');

    // Title + level
    ctx.textAlign = 'left';
    ctx.fillStyle = '#f5f0e8';
    ctx.font = 'bold 48px sans-serif';
    ctx.fillText(formLabel, 40, 70);
    ctx.textAlign = 'right';
    ctx.fillStyle = '#ffe599';
    ctx.font = 'bold 48px sans-serif';
    ctx.fillText(formLevel, w - 40, 70);

    // TRIBUTE VALUE
    ctx.textAlign = 'left';
    ctx.fillStyle = '#9a9086';
    ctx.font = 'bold 22px sans-serif';
    ctx.fillText('TRIBUTE VALUE', 40, 112);

    // GREAT +2
    ctx.fillStyle = '#c9a0ff';
    ctx.font = 'bold 28px sans-serif';
    ctx.fillText('GREAT +2', 40, 152);

    const TICKETS = {
      6:  [347,93,156,342,62, 3645],
      12: [505,71,118,259,47, 41519],
      21: [639,52,86,189,34, 1596123],
    };
    const lvNum = parseInt(String(formLevel).replace(/[^0-9]/g,''), 10) || 12;
    const baseRow = TICKETS[lvNum] || TICKETS[12];
    const isFrenzy = params.get('frenzy') === '1';
    const row = isFrenzy ? [0, baseRow[1], baseRow[2], baseRow[3], baseRow[4], baseRow[5]] : baseRow;
    const sum = row[0]+row[1]+row[2]+row[3]+row[4];
    const pct = (n) => ((1000*n/sum)/10).toFixed(1) + '%';
    const merchantForms = new Set([
      'coffin_lid_greatsword','coral_altar_blade','rusty_coffin_nail','shroud_wrapped_grave_knife',
      'gravediggers_shovel','broken_tombstone_greatsword','bell_that_wakes_the_dead',
      'torch_of_wandering_souls','gravekeepers_scythe','uprooted_grave','graveyard_of_the_dead',
      'key_to_the_underworld','yggdrasil','fallen_branch','fish_skewer','kraken_tentacle'
    ]);
    const isMerchant = merchantForms.has(swordForm) || params.get('merchant') === '1';
    const showGreat = params.get('great') !== '0';
    let tribute = row[5] * (isMerchant ? 2 : 1);
    const greatMult = parseFloat(params.get('greatMult') || '2.5');
    let greatBonus = 0;
    let multLabel = '1.0x';
    if (showGreat) {
      tribute = Math.round(tribute * (2.5 / (1.5 * 1.5)));
      // Exact Steam ForgeTax formula (verified on ft-2: 92,264 - 92,264/2.5 = 55,358; ft-5: 4,894,927 - 4,894,927/3.45 = 3,476,151)
      greatBonus = Math.round(tribute - tribute / greatMult);
      multLabel = greatMult.toFixed(greatMult % 1 === 0 ? 1 : (Math.round(greatMult * 100) % 10 === 0 ? 1 : 2)) + 'x';
    }
    // +bonus · mult under GREAT
    ctx.fillStyle = '#e8e0d4';
    ctx.font = 'bold 24px sans-serif';
    if (showGreat) {
      ctx.fillText('+' + greatBonus.toLocaleString('en-US') + ' G · ' + multLabel, 40, 188);
    }

    // Big gold value right
    ctx.textAlign = 'right';
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 68px sans-serif';
    ctx.fillText(tribute.toLocaleString('en-US') + ' G', w - 40, 150);

    // Charge cells top-right (dynamic per state: ft-2 1/10, ft-5 10/10 FRENZY 3.1s)
    const chargeParam = params.get('charge');
    const charge = isFrenzy ? 10 : (chargeParam !== null ? parseInt(chargeParam, 10) : (lvNum >= 21 ? 10 : 1));
    ctx.fillStyle = isFrenzy ? '#80f5a8' : '#c8c0b4';
    ctx.font = 'bold 22px sans-serif';
    ctx.fillText(isFrenzy ? '3.1s · 10 / 10' : (charge + ' / 10'), w - 40, 188);
    const cellW = 18, cellH = 14, gap = 4;
    const totalCellsW = 10 * cellW + 9 * gap;
    const cellStartX = w - 40 - totalCellsW;
    for (let i = 0; i < 10; i++) {
      ctx.fillStyle = i < charge ? (isFrenzy ? '#ffb84d' : '#ff9d3b') : '#2a2420';
      if (isFrenzy) { ctx.shadowColor = '#ffaa33'; ctx.shadowBlur = 8; }
      ctx.fillRect(cellStartX + i * (cellW + gap), 200, cellW, cellH);
      ctx.shadowBlur = 0;
      ctx.strokeStyle = isFrenzy ? '#ffe099' : '#5a5048';
      ctx.lineWidth = 1;
      ctx.strokeRect(cellStartX + i * (cellW + gap), 200, cellW, cellH);
    }
    if (isFrenzy) {
      ctx.textAlign = 'center';
      ctx.fillStyle = '#62f29c';
      ctx.shadowColor = '#30d878';
      ctx.shadowBlur = 14;
      ctx.font = 'bold 34px sans-serif';
      ctx.fillText('FRENZY', w / 2, 246);
      ctx.shadowBlur = 0;
    }

    const cols = [
      { label: '破坏', pct: pct(row[0]), color: '#ff6a5c', w: row[0]/sum },
      { label: '损伤', pct: pct(row[1]), color: '#ffa04d', w: row[1]/sum },
      { label: '维持', pct: pct(row[2]), color: '#9be27a', w: row[2]/sum },
      { label: '成功', pct: pct(row[3]), color: '#78d2ff', w: row[3]/sum },
      { label: '大成功', pct: pct(row[4]), color: '#e0b0ff', w: row[4]/sum },
    ];
    ctx.textAlign = 'center';
    const colW = (w - 80) / 5;
    cols.forEach((c, idx) => {
      const cx = 40 + colW * (idx + 0.5);
      ctx.fillStyle = c.color;
      ctx.font = 'bold 26px sans-serif';
      ctx.fillText(c.label, cx, 300);
      ctx.fillStyle = '#fff8f0';
      ctx.font = 'bold 44px sans-serif';
      ctx.fillText(c.pct, cx, 360);
    });

    // Thin glowing probability line at bottom (ft-2) — not thick stacked blocks
    let bx = 40;
    const totalW = w - 80;
    const barY = 420;
    cols.forEach(c => {
      const sw = totalW * c.w;
      const grd = ctx.createLinearGradient(bx, barY, bx + sw, barY);
      grd.addColorStop(0, c.color);
      grd.addColorStop(1, c.color);
      ctx.fillStyle = c.color;
      ctx.shadowColor = c.color;
      ctx.shadowBlur = 12;
      ctx.fillRect(bx, barY, Math.max(1, sw - 1), 6);
      bx += sw;
    });
    ctx.shadowBlur = 0;
  });

  const boardMesh = new THREE.Mesh(
    new THREE.BoxGeometry(1.48, 0.88, 0.05),
    [mats.oak, mats.oak, mats.oak, mats.oak, new THREE.MeshBasicMaterial({ map: boardTex }), mats.dark_wood]
  );
  boardMesh.position.set(0.38, 1.78, -1.00);
  scene.add(boardMesh);

  // Tilted hanging paper calendar (ft-2): handwritten X, scales, START, 29/30
  const calTex = makeCanvasTex(512, 640, (ctx, w, h) => {
    // aged paper
    ctx.fillStyle = '#e6d9c4';
    ctx.fillRect(0, 0, w, h);
    // faint graph dots
    ctx.fillStyle = 'rgba(120,100,80,0.18)';
    for (let y = 20; y < h; y += 18)
      for (let x = 16; x < w; x += 18)
        ctx.fillRect(x, y, 2, 2);
    // soft left curl shadow
    const sh = ctx.createLinearGradient(0, 0, 40, 0);
    sh.addColorStop(0, 'rgba(80,60,40,0.25)');
    sh.addColorStop(1, 'rgba(80,60,40,0)');
    ctx.fillStyle = sh;
    ctx.fillRect(0, 0, 48, h);

    // Rough 5x6-ish handwritten day grid (partial month look of ft-2)
    // Row content inspired by ft-2 crop: crosses, START, scales, 29 circled, 30
    // Prominent START + clear blue scales icon (ft-2)
    ctx.fillStyle = '#c4281c';
    ctx.font = 'bold 48px Georgia, serif';
    ctx.fillText('START', 28, 108);
    // Blue balance / scales of justice (larger, ft-2)
    const sx = 310, sy = 58;
    ctx.strokeStyle = '#1a4f9c';
    ctx.fillStyle = '#1a4f9c';
    ctx.lineWidth = 7;
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';
    // stand
    ctx.beginPath();
    ctx.moveTo(sx, sy); ctx.lineTo(sx, sy + 64);
    ctx.moveTo(sx - 24, sy + 64); ctx.lineTo(sx + 24, sy + 64);
    ctx.stroke();
    // beam
    ctx.beginPath();
    ctx.moveTo(sx - 62, sy + 12); ctx.lineTo(sx + 62, sy + 12);
    ctx.stroke();
    // pivot diamond
    ctx.beginPath();
    ctx.moveTo(sx, sy + 2); ctx.lineTo(sx + 9, sy + 12); ctx.lineTo(sx, sy + 22); ctx.lineTo(sx - 9, sy + 12);
    ctx.closePath(); ctx.fill();
    // pans (cups)
    for (const px of [sx - 62, sx + 62]) {
      ctx.beginPath();
      ctx.moveTo(px, sy + 12);
      ctx.lineTo(px - 20, sy + 40);
      ctx.lineTo(px + 20, sy + 40);
      ctx.closePath();
      ctx.stroke();
      ctx.beginPath();
      ctx.moveTo(px - 20, sy + 40);
      ctx.quadraticCurveTo(px, sy + 52, px + 20, sy + 40);
      ctx.stroke();
    }

    const rows = [
      [null, 'X', 'X', '0', '1', '2'],
      ['6x', '17x', '18s', '9', '10x', ''],
      ['22x', '23', '24', '25x', '26x', '27'],
      ['29c', '30', '', '', '', ''],
    ];
    const cellW = 74, cellH = 105;
    const ox = 28, oy = 140;
    for (let r = 0; r < rows.length; r++) {
      for (let c = 0; c < rows[r].length; c++) {
        const cell = rows[r][c];
        if (cell === null || cell === '') continue;
        const x = ox + c * cellW;
        const y = oy + r * cellH;
        const raw = cell.replace(/[xs]/g, '');
        // number or START
        if (raw === 'START') {
          ctx.fillStyle = '#c4281c';
          ctx.font = 'bold 26px cursive, sans-serif';
          ctx.fillText('START', x + 2, y + 55);
          continue;
        }
        ctx.fillStyle = '#2a2218';
        ctx.font = 'bold 36px cursive, sans-serif';
        ctx.fillText(raw, x + 14, y + 48);
        if (cell.includes('x')) {
          ctx.strokeStyle = '#c4281c';
          ctx.lineWidth = 5;
          ctx.lineCap = 'round';
          ctx.beginPath();
          ctx.moveTo(x + 6, y + 12);
          ctx.lineTo(x + 58, y + 78);
          ctx.moveTo(x + 58, y + 12);
          ctx.lineTo(x + 8, y + 78);
          ctx.stroke();
        }
        if (cell.includes('s')) {
          // blue scales icon
          ctx.strokeStyle = '#2a6bb8';
          ctx.lineWidth = 3;
          ctx.beginPath();
          ctx.moveTo(x + 18, y + 70);
          ctx.lineTo(x + 50, y + 70);
          ctx.moveTo(x + 34, y + 58);
          ctx.lineTo(x + 34, y + 82);
          ctx.moveTo(x + 18, y + 70);
          ctx.lineTo(x + 14, y + 84);
          ctx.lineTo(x + 22, y + 84);
          ctx.moveTo(x + 50, y + 70);
          ctx.lineTo(x + 46, y + 84);
          ctx.lineTo(x + 54, y + 84);
          ctx.stroke();
        }
        if (cell.includes('c')) {
          ctx.strokeStyle = '#c4281c';
          ctx.lineWidth = 4;
          ctx.beginPath();
          ctx.arc(x + 30, y + 42, 28, 0, Math.PI * 2);
          ctx.stroke();
        }
      }
    }
    // extra scattered red X marks near top like ft-2
    ctx.strokeStyle = '#b9261b';
    ctx.lineWidth = 4;
    for (const [ax, ay] of [[60, 30], [140, 25], [220, 35], [300, 28], [380, 40], [100, 55]]) {
      ctx.beginPath();
      ctx.moveTo(ax, ay); ctx.lineTo(ax + 28, ay + 32);
      ctx.moveTo(ax + 28, ay); ctx.lineTo(ax, ay + 32);
      ctx.stroke();
    }
  });
  const calMesh = new THREE.Mesh(
    new THREE.PlaneGeometry(0.78, 1.02),
    new THREE.MeshStandardMaterial({ map: calTex, roughness: 0.92, metalness: 0.0 })
  );
  // Tilted hanging paper left of board (ft-2)
  calMesh.position.set(-1.48, 1.98, -1.28);
  calMesh.rotation.z = 0.14;
  calMesh.rotation.y = 0.08;
  scene.add(calMesh);

  // Bottom-left: small gold coin icon + number (ft-2), not a wooden frame
  const goldAmt = params.get('gold') || '12000';
  const goldTex = makeCanvasTex(420, 96, (ctx, w, h) => {
    ctx.clearRect(0, 0, w, h);
    // coin
    const cx = 38, cy = h / 2, r = 28;
    ctx.beginPath();
    ctx.arc(cx, cy, r, 0, Math.PI * 2);
    ctx.fillStyle = '#e0b040';
    ctx.fill();
    ctx.strokeStyle = '#a87820';
    ctx.lineWidth = 4;
    ctx.stroke();
    ctx.beginPath();
    ctx.arc(cx, cy, r - 8, 0, Math.PI * 2);
    ctx.strokeStyle = '#f0d878';
    ctx.lineWidth = 3;
    ctx.stroke();
    ctx.fillStyle = '#8a5a10';
    ctx.font = 'bold 28px serif';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText('G', cx, cy + 1);
    // amount
    ctx.textAlign = 'left';
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 52px sans-serif';
    const n = Number(goldAmt);
    const label = Number.isFinite(n) ? n.toLocaleString('en-US') : String(goldAmt);
    ctx.strokeStyle = 'rgba(0,0,0,0.45)';
    ctx.lineWidth = 6;
    ctx.strokeText(label, 80, h / 2 + 2);
    ctx.fillText(label, 80, h / 2 + 2);
  });
  const goldMesh = new THREE.Mesh(
    new THREE.PlaneGeometry(0.55, 0.13),
    new THREE.MeshBasicMaterial({ map: goldTex, transparent: true, depthWrite: false })
  );
  goldMesh.position.set(-0.72, 1.08, 1.55);
  goldMesh.rotation.x = -0.18;
  goldMesh.scale.set(1.15, 1.15, 1);
  scene.add(goldMesh);



} else {
  // === VIEW 2: DRAGON ALTAR BARS + RELIC VENDING MACHINE + GHOST MERCHANT (matches ft-1 + ft-3 + ft-4!) ===
  camera.position.set(-0.35, 1.52, 2.45);
  camera.lookAt(-0.85, 1.35, -0.55);

  const warmCenter = new THREE.PointLight(0xffa055, 5.2, 9.0, 1.5);
  warmCenter.position.set(-0.2, 2.6, 1.8);
  warmCenter.castShadow = true;
  scene.add(warmCenter);

  const dragonGlow = new THREE.PointLight(0xff1e10, 5.0, 5.5, 1.6);
  dragonGlow.position.set(-1.05, 1.75, -0.75);
  scene.add(dragonGlow);

  const bellLight = new THREE.PointLight(0xffc978, 5.5, 4.5, 1.5);
  bellLight.position.set(-1.55, 1.35, 0.85);
  scene.add(bellLight);
  const slotLight = new THREE.PointLight(0xffd699, 5.2, 4.5, 1.5);
  slotLight.position.set(1.45, 1.05, 0.95);
  scene.add(slotLight);
  const vendLight = new THREE.PointLight(0xffe09c, 6.0, 6.5, 1.4);
  vendLight.position.set(1.75, 2.05, 0.65);
  scene.add(vendLight);

  const ghostGlow = new THREE.PointLight(0x52a8dc, 2.6, 5.0, 1.6);
  ghostGlow.position.set(-2.9, 1.6, 0.3);
  scene.add(ghostGlow);

  const [barsObj, bellObj, swordObj, vendObj, ghostObj] = await Promise.all([
    loadOBJ('/Models/DragonBars.obj'),
    loadOBJ('/Models/TributeBell.obj'),
    loadOBJ('/Models/Sword.obj', { metal: mats.blade }),
    loadOBJ('/Models/VendingMachine.obj'),
    loadOBJ('/Models/GhostMerchant.obj')
  ]);

  // Pitch-black dragon alcove behind DragonBars
  const voidBox = new THREE.Mesh(
    new THREE.PlaneGeometry(2.4, 2.2),
    new THREE.MeshBasicMaterial({ color: 0x000000 })
  );
  voidBox.position.set(-1.05, 1.62, -1.15);
  scene.add(voidBox);

  // Glowing Red Vertical-Slit Dragon Eye (matching ft-1!)
  const eyeTex = makeCanvasTex(512, 256, (ctx, w, h) => {
    ctx.fillStyle = '#000000';
    ctx.fillRect(0, 0, w, h);
    const grad = ctx.createRadialGradient(w/2, h/2, 18, w/2, h/2, 210);
    grad.addColorStop(0, '#ff6820');
    grad.addColorStop(0.45, '#d9220e');
    grad.addColorStop(0.82, '#5c0702');
    grad.addColorStop(1, '#000000');
    ctx.save();
    ctx.beginPath();
    ctx.moveTo(45, h/2);
    ctx.quadraticCurveTo(w/2, 24, w - 45, h/2);
    ctx.quadraticCurveTo(w/2, h - 24, 45, h/2);
    ctx.closePath();
    ctx.fillStyle = grad;
    ctx.fill();
    // Vertical slit pupil
    ctx.fillStyle = '#050000';
    ctx.beginPath();
    ctx.ellipse(w/2, h/2, 15, 86, 0, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  });
  const eyePlane = new THREE.Mesh(
    new THREE.PlaneGeometry(1.18, 0.56),
    new THREE.MeshBasicMaterial({ map: eyeTex, transparent: true })
  );
  eyePlane.position.set(-1.05, 1.78, -1.06);
  scene.add(eyePlane);

  // Soft claw scratches on right post (ft-1) — dark/subtle, not bright red bars
  const clawTex = makeCanvasTex(160, 420, (ctx, w, h) => {
    ctx.clearRect(0, 0, w, h);
    for (let k = 0; k < 3; k++) {
      const cy = 80 + k * 125;
      ctx.strokeStyle = k === 0 ? 'rgba(160,40,28,0.55)' : 'rgba(90,28,22,0.45)';
      ctx.lineWidth = 7;
      ctx.lineCap = 'round';
      for (let s = -1; s <= 1; s++) {
        ctx.beginPath();
        ctx.moveTo(42 + s * 18, cy - 28);
        ctx.lineTo(118 + s * 14, cy + 30);
        ctx.stroke();
      }
    }
  });
  const clawPlane = new THREE.Mesh(
    new THREE.PlaneGeometry(0.26, 0.78),
    new THREE.MeshBasicMaterial({ map: clawTex, transparent: true, opacity: 0.7 })
  );
  clawPlane.position.set(0.22, 1.72, -0.55);
  // omit bright red claw bars (regression vs ft-1)
  // scene.add(clawPlane);

  // Soft right warm fill only (ft-1 furnace glow) — no fake red bar/box props
  const rightWarm = new THREE.PointLight(0xff8a30, 3.2, 4.5, 1.5);
  rightWarm.position.set(1.25, 1.25, 0.55);
  scene.add(rightWarm);
  const dragonFillExtra = new THREE.PointLight(0xffc090, 4.0, 7.0, 1.4);
  dragonFillExtra.position.set(-0.6, 2.0, 1.2);
  scene.add(dragonFillExtra);


  barsObj.position.set(-1.05, 0.0, -0.78);
  scene.add(barsObj);

  bellObj.position.set(-1.85, 0.63, 0.05);
  bellObj.scale.setScalar(1.05);
  scene.add(bellObj);

  // Ground prop near bell: handled tool (ft-1), not a second sword lying in frame
  swordObj.position.set(-1.70, 0.62, 0.25);
  swordObj.rotation.set(1.35, 0.5, 0.15);
  swordObj.scale.setScalar(0.32);
  scene.add(swordObj);

  // Vending kept off-frame for ft-1 dragon close-up
  vendObj.position.set(4.5, 0.0, -0.68);
  vendObj.rotation.y = -0.18;

  // Vending Machine digital "00" sword-coin counter & bay labels
  const counterTex = makeCanvasTex(320, 128, (ctx, w, h) => {
    ctx.fillStyle = '#0c0d0f';
    ctx.fillRect(0, 0, w, h);
    ctx.fillStyle = '#f5d782';
    ctx.font = 'bold 42px sans-serif';
    ctx.fillText('剑币', 22, 78);
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 78px monospace';
    ctx.fillText('02', 155, 92);
  });
  const counterMesh = new THREE.Mesh(
    new THREE.PlaneGeometry(0.74, 0.28),
    new THREE.MeshBasicMaterial({ map: counterTex })
  );
  counterMesh.position.set(5.5, 0.56, -0.10);
  counterMesh.rotation.y = -0.18;

  // Ghost merchant off-frame for ft-1 dragon close-up
  ghostObj.position.set(-6.0, 0.35, -0.65);
  ghostObj.rotation.y = 0.42;
  ghostObj.scale.setScalar(0.92);

  // Bottom-left gold coin + 0 (ft-1) — cleanly inside viewport with safe margin
  const dGoldAmt = params.get('gold') || '0';
  const dGoldTex = makeCanvasTex(320, 96, (ctx, w, h) => {
    ctx.clearRect(0, 0, w, h);
    const cx = 38, cy = h / 2, r = 26;
    ctx.beginPath(); ctx.arc(cx, cy, r, 0, Math.PI * 2);
    ctx.fillStyle = '#e8c44a'; ctx.fill();
    ctx.strokeStyle = '#a07820'; ctx.lineWidth = 4; ctx.stroke();
    ctx.beginPath(); ctx.arc(cx, cy, r - 7, 0, Math.PI * 2);
    ctx.strokeStyle = '#f4de80'; ctx.lineWidth = 2.5; ctx.stroke();
    ctx.fillStyle = '#6b4a10'; ctx.font = 'bold 26px serif';
    ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    ctx.fillText('G', cx, cy + 1);
    ctx.textAlign = 'left';
    ctx.font = 'bold 48px sans-serif';
    ctx.fillStyle = '#fff8e2';
    ctx.strokeStyle = 'rgba(0,0,0,0.65)'; ctx.lineWidth = 6;
    const dn = Number(dGoldAmt);
    const dLabel = Number.isFinite(dn) ? dn.toLocaleString('en-US') : String(dGoldAmt);
    ctx.strokeText(dLabel, 78, h / 2 + 2);
    ctx.fillText(dLabel, 78, h / 2 + 2);
  });
  const dGold = new THREE.Mesh(
    new THREE.PlaneGeometry(0.36, 0.108),
    new THREE.MeshBasicMaterial({ map: dGoldTex, transparent: true, depthWrite: false, depthTest: false, side: THREE.DoubleSide })
  );
  // Camera-space bottom-left: at z=-1.15, frustum halfW=0.868, halfH=0.488 -> left edge=-0.81, bottom=-0.454 (clean margin!)
  dGold.position.set(-0.63, -0.40, -1.15);
  camera.add(dGold);
  if (!scene.children.includes(camera)) scene.add(camera);
}

window.__STAGE = 'rendering';
renderer.render(scene, camera);
window.__STAGE = 'done';
window.__RENDER_DONE = true;
} catch (err) { window.__ERR = String(err && err.stack || err); console.error('RENDER_ERR:', window.__ERR); }
