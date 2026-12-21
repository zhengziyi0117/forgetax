import * as THREE from './three.module.min.js';
window.__STAGE = 'start';
try {

const params = new URLSearchParams(location.search);
const view = params.get('view') || 'anvil';

const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
renderer.setSize(1280, 720);
renderer.setPixelRatio(1);
renderer.toneMapping = THREE.ACESFilmicToneMapping;
renderer.toneMappingExposure = 1.18;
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
scene.add(new THREE.AmbientLight(0x3a2820, 1.15));
scene.add(new THREE.HemisphereLight(0xffcf9a, 0x261a16, 1.1));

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

  // Painted 2D sword sprite laid flat on the anvil (matches original ForgeTax look).
  // Texture is tip-up; we rotate so tip points +X (right), grip -X (left), broad face up.
  // Painted sprite on anvil: tip-up PNG rotated so tip=right/grip=left, plane nearly flat
  // but tipped toward camera enough that eye-level framing still shows the broad face (ft-2).
  const swordTex = await loadTex('/Textures/Swords/' + swordForm + '.png', true, 1, 1, true);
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
  let bladeLen = 1.92;
  let bladeWid = 0.78;
  if (wideForms.test(swordForm)) { bladeLen = 1.98; bladeWid = 1.05; }
  else if (midForms.test(swordForm)) { bladeLen = 1.95; bladeWid = 0.92; }
  const swordGeo = new THREE.PlaneGeometry(bladeLen, bladeWid);
  const swordObj = new THREE.Mesh(swordGeo, swordMat);
  // More tip-toward-camera so eye-level framing still reads the broad painted face (ft-2).
  swordObj.rotation.x = -Math.PI / 2 + 0.58;
  swordObj.rotation.z = -0.12;
  const anvilTopY = 1.24;
  swordObj.position.set(0.06, anvilTopY + 0.06, 0.12);
  scene.add(swordObj);

  if (params.get('rainbow') === '1') {
    // Strong multicolor great-success bloom covering the sword (ft-5), not faint streaks.
    const cols = [0xff66cc, 0x66ffcc, 0xffee66, 0x88aaff, 0xff8844, 0xff44aa, 0x44ffaa];
    cols.forEach((c, i) => {
      const L = new THREE.PointLight(c, 3.2, 3.8, 1.3);
      L.position.set(-0.7 + i * 0.28, 1.50 + (i % 2) * 0.18, 0.68);
      scene.add(L);
    });
    // Extra fill so the whole blade reads as neon rainbow energy (ft-5)
    const fillR = new THREE.PointLight(0xff66aa, 2.8, 4.0, 1.2);
    fillR.position.set(0.1, 1.7, 0.9);
    scene.add(fillR);
    // Broad additive glow sheet behind/around the blade
    const glowTex = makeCanvasTex(512, 192, (ctx, w, h) => {
      ctx.clearRect(0, 0, w, h);
      const g = ctx.createLinearGradient(0, 0, w, 0);
      g.addColorStop(0.00, 'rgba(255,80,200,0)');
      g.addColorStop(0.12, 'rgba(255,80,200,0.85)');
      g.addColorStop(0.28, 'rgba(80,255,200,0.9)');
      g.addColorStop(0.45, 'rgba(255,240,80,0.95)');
      g.addColorStop(0.62, 'rgba(120,160,255,0.9)');
      g.addColorStop(0.78, 'rgba(255,120,60,0.9)');
      g.addColorStop(0.92, 'rgba(255,60,180,0.85)');
      g.addColorStop(1.00, 'rgba(255,60,180,0)');
      ctx.fillStyle = g;
      ctx.fillRect(0, h*0.15, w, h*0.7);
      // hot core
      const g2 = ctx.createLinearGradient(0, 0, w, 0);
      g2.addColorStop(0, 'rgba(255,255,255,0)');
      g2.addColorStop(0.3, 'rgba(255,255,255,0.55)');
      g2.addColorStop(0.5, 'rgba(255,255,255,0.75)');
      g2.addColorStop(0.7, 'rgba(255,255,255,0.55)');
      g2.addColorStop(1, 'rgba(255,255,255,0)');
      ctx.fillStyle = g2;
      ctx.fillRect(0, h*0.35, w, h*0.3);
    });
    const glow = new THREE.Mesh(
      new THREE.PlaneGeometry(bladeLen * 1.05, bladeWid * 1.35),
      new THREE.MeshBasicMaterial({
        map: glowTex, transparent: true, depthWrite: false,
        blending: THREE.AdditiveBlending, side: THREE.DoubleSide, opacity: 0.95
      })
    );
    glow.rotation.copy(swordObj.rotation);
    glow.position.set(0.06, anvilTopY + 0.09, 0.10);
    scene.add(glow);
    // jagged lightning tendrils
    const streakMat = new THREE.MeshBasicMaterial({
      color: 0xffffff, transparent: true, opacity: 0.55, depthWrite: false,
      blending: THREE.AdditiveBlending, side: THREE.DoubleSide
    });
    for (let i = 0; i < 8; i++) {
      const streak = new THREE.Mesh(new THREE.PlaneGeometry(1.85 - i * 0.08, 0.07 + (i%3)*0.02), streakMat.clone());
      streak.material.color.set(cols[i % cols.length]);
      streak.position.set(0.04, anvilTopY + 0.14 + i * 0.03, 0.22 - i * 0.025);
      streak.rotation.x = -0.45;
      streak.rotation.z = -0.14 + (i - 3) * 0.04;
      scene.add(streak);
    }
  }


  // Hammer more visible at right (match ft-2)
  hammerObj.position.set(0.95, 1.42, 0.72);
  hammerObj.rotation.set(0.15, -0.35, -0.95);
  hammerObj.scale.setScalar(0.95);
  scene.add(hammerObj);

  furnaceObj.position.set(-2.85, 0.0, -0.85);
  furnaceObj.rotation.y = 0.45;
  scene.add(furnaceObj);

  // Wall-mounted Probability Blackboard (exact Steam ForgeTax ft-2 layout in Chinese!)
  const boardTex = makeCanvasTex(1024, 540, (ctx, w, h) => {
    ctx.fillStyle = '#5a3d28';
    ctx.fillRect(0, 0, w, h);
    ctx.strokeStyle = '#2a1810';
    ctx.lineWidth = 8;
    ctx.strokeRect(4, 4, w - 8, h - 8);

    // Header: Sword Name + Level
    ctx.fillStyle = '#f5f0e8';
    ctx.font = 'bold 54px sans-serif';
    const formLabel = (params.get('label') || '还算好用的铁剑');
    const formLevel = (params.get('level') || '+12');
    ctx.fillText(formLabel, 46, 86);
    ctx.textAlign = 'right';
    ctx.fillStyle = '#ffe599';
    ctx.fillText(formLevel, w - 46, 86);

    // Tribute Value
    ctx.textAlign = 'left';
    ctx.fillStyle = '#9d948a';
    ctx.font = 'bold 26px sans-serif';
    ctx.fillText('纳贡剑值', 46, 152);
    ctx.fillStyle = '#b48bff';
    ctx.font = 'bold 30px sans-serif';
    ctx.fillText('大成功 +2  ·  ×2.5 永久倍率', 46, 198);

    // Level-based tickets (weights) + base tribute before great.
    // Forge base=320: +6=3645, +12=41519, +21=1,596,123.
    // Merchant (Funerary/Fish/WorldTree) base=640: double those.
    // GREAT +2 stores GreatMult = 2.5 / 1.5^2 = 1.111... so merchant+12 great = 92264 (matches ft-2).
    const TICKETS = {
      6:  [347,93,156,342,62, 3645],
      12: [505,71,118,259,47, 41519],
      21: [639,52,86,189,34, 1596123],
    };
    const lvNum = parseInt(String(formLevel).replace(/[^0-9]/g,''), 10) || 12;
    const row = TICKETS[lvNum] || TICKETS[12];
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
    if (showGreat) {
      tribute = Math.round(tribute * (2.5 / (1.5 * 1.5)));
    }
    const valStr = tribute.toLocaleString('en-US') + ' G';

    ctx.textAlign = 'right';
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 72px sans-serif';
    ctx.fillText(valStr, w - 46, 182);

    // 10-pip Frenzy charge bar
    ctx.fillStyle = '#b8afa4';
    ctx.font = 'bold 24px sans-serif';
    ctx.fillText('入神充能 7 / 10', w - 46, 224);
    for (let i = 0; i < 10; i++) {
      ctx.fillStyle = i < 7 ? '#ff9d3b' : '#3a332e';
      ctx.fillRect(w - 46 - (10 - i) * 34 + 6, 240, 26, 18);
    }

    const cols = [
      { label: '破坏', pct: pct(row[0]), color: '#ff5c5c', bar: '#e84848', w: row[0]/sum },
      { label: '损伤', pct: pct(row[1]), color: '#ffa94d', bar: '#f08c2b', w: row[1]/sum },
      { label: '维持', pct: pct(row[2]), color: '#9be27a', bar: '#6cc955', w: row[2]/sum },
      { label: '成功', pct: pct(row[3]), color: '#78d2ff', bar: '#47b8f5', w: row[3]/sum },
      { label: '大成功', pct: pct(row[4]), color: '#f28cff', bar: '#e066ff', w: row[4]/sum },
    ];
    ctx.textAlign = 'center';
    const colW = (w - 92) / 5;
    cols.forEach((c, idx) => {
      const cx = 46 + colW * (idx + 0.5);
      ctx.fillStyle = c.bar;
      ctx.fillRect(46 + colW * idx + 8, 290, colW - 16, 6);
      ctx.fillStyle = c.color;
      ctx.font = 'bold 28px sans-serif';
      ctx.fillText(c.label, cx, 342);
      ctx.fillStyle = '#fff5ea';
      ctx.font = 'bold 46px sans-serif';
      ctx.fillText(c.pct, cx, 405);
    });

    // Bottom segmented gradient probability bar
    let bx = 46;
    const totalW = w - 92;
    cols.forEach(c => {
      const sw = totalW * c.w;
      ctx.fillStyle = c.bar;
      ctx.fillRect(bx, 456, sw - 2, 20);
      bx += sw;
    });
  });

  const boardMesh = new THREE.Mesh(
    new THREE.BoxGeometry(1.48, 0.88, 0.05),
    [mats.oak, mats.oak, mats.oak, mats.oak, new THREE.MeshBasicMaterial({ map: boardTex }), mats.dark_wood]
  );
  boardMesh.position.set(0.38, 1.78, -1.00);
  scene.add(boardMesh);

  // Pinned 24-Day Paper Wall Calendar (left of board, matching ft-2!)
  const calTex = makeCanvasTex(512, 640, (ctx, w, h) => {
    ctx.fillStyle = '#dfd3be';
    ctx.fillRect(0, 0, w, h);
    ctx.fillStyle = '#2d241c';
    ctx.font = 'bold 34px sans-serif';
    ctx.fillText('24 天巨龙契约', 110, 56);
    for (let d = 1; d <= 24; d++) {
      const col = (d - 1) % 6;
      const row = Math.floor((d - 1) / 6);
      const x = 36 + col * 74;
      const y = 110 + row * 120;
      ctx.strokeStyle = '#998b76';
      ctx.lineWidth = 2;
      ctx.strokeRect(x, y, 66, 98);
      ctx.fillStyle = '#2b221a';
      ctx.font = 'bold 30px sans-serif';
      ctx.fillText(String(d), x + 16, y + 40);
      if (d % 3 === 0) {
        ctx.fillStyle = '#2a6bb8';
        ctx.font = 'bold 20px sans-serif';
        ctx.fillText('商', x + 22, y + 82);
      }
      if (d < 12) {
        ctx.strokeStyle = '#b9261b';
        ctx.lineWidth = 5;
        ctx.beginPath();
        ctx.moveTo(x + 8, y + 12); ctx.lineTo(x + 58, y + 86);
        ctx.moveTo(x + 58, y + 12); ctx.lineTo(x + 8, y + 86);
        ctx.stroke();
      } else if (d === 12) {
        ctx.strokeStyle = '#c4241a';
        ctx.lineWidth = 5;
        ctx.beginPath();
        ctx.arc(x + 33, y + 48, 28, 0, Math.PI * 2);
        ctx.stroke();
      }
    }
  });
  const calMesh = new THREE.Mesh(
    new THREE.PlaneGeometry(0.72, 0.96),
    new THREE.MeshStandardMaterial({ map: calTex, roughness: 0.9 })
  );
  // Fully left of the probability board so day columns 6/12/18/24 stay readable (ft-2 framing).
  calMesh.position.set(-1.55, 1.95, -1.35);
  calMesh.rotation.z = 0.03;
  scene.add(calMesh);

  // Bottom-left diegetic gold counter (ft-2)
  const goldTex = makeCanvasTex(512, 160, (ctx, w, h) => {
    ctx.fillStyle = '#2a1c10';
    ctx.fillRect(0, 0, w, h);
    ctx.strokeStyle = '#c9a227';
    ctx.lineWidth = 6;
    ctx.strokeRect(4, 4, w-8, h-8);
    ctx.fillStyle = '#e8c84a';
    ctx.font = 'bold 36px sans-serif';
    ctx.fillText('持有金币', 28, 58);
    ctx.fillStyle = '#fff6c8';
    ctx.font = 'bold 64px sans-serif';
    ctx.fillText('12,480 G', 28, 125);
  });
  const goldMesh = new THREE.Mesh(
    new THREE.BoxGeometry(0.62, 0.22, 0.04),
    [mats.dark_wood, mats.dark_wood, mats.dark_wood, mats.dark_wood, new THREE.MeshBasicMaterial({ map: goldTex }), mats.dark_wood]
  );
  // Raised so "12,480 G" clears the bottom edge in every anvil framing.
  goldMesh.position.set(-0.48, 1.18, 1.72);
  goldMesh.rotation.x = -0.28;
  goldMesh.rotation.y = 0.10;
  goldMesh.scale.set(1.08, 1.08, 1.0);
  scene.add(goldMesh);


} else {
  // === VIEW 2: DRAGON ALTAR BARS + RELIC VENDING MACHINE + GHOST MERCHANT (matches ft-1 + ft-3 + ft-4!) ===
  camera.position.set(0.35, 1.56, 3.05);
  camera.lookAt(0.28, 1.32, -0.5);

  const warmCenter = new THREE.PointLight(0xffa055, 3.8, 9.0, 1.5);
  warmCenter.position.set(-0.2, 2.6, 1.8);
  warmCenter.castShadow = true;
  scene.add(warmCenter);

  const dragonGlow = new THREE.PointLight(0xff1e10, 4.2, 5.5, 1.6);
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

  // 3 Red Dragon Rage Claw Marks on the stone pillar right of DragonBars (matching ft-1!)
  const clawTex = makeCanvasTex(160, 420, (ctx, w, h) => {
    ctx.clearRect(0, 0, w, h);
    for (let k = 0; k < 3; k++) {
      const cy = 75 + k * 135;
      ctx.strokeStyle = k < 2 ? '#e8261c' : '#4a1210';
      ctx.lineWidth = 14;
      ctx.lineCap = 'round';
      for (let s = -1; s <= 1; s++) {
        ctx.beginPath();
        ctx.moveTo(35 + s*22, cy - 38);
        ctx.lineTo(125 + s*22, cy + 38);
        ctx.stroke();
      }
    }
  });
  const clawPlane = new THREE.Mesh(
    new THREE.PlaneGeometry(0.32, 0.92),
    new THREE.MeshBasicMaterial({ map: clawTex, transparent: true })
  );
  clawPlane.position.set(0.30, 1.88, -0.58);
  scene.add(clawPlane);

  barsObj.position.set(-1.05, 0.0, -0.78);
  scene.add(barsObj);

  bellObj.position.set(-1.85, 0.63, 0.05);
  bellObj.scale.setScalar(1.05);
  scene.add(bellObj);

  swordObj.position.set(-0.92, 0.68, -0.05);
  swordObj.rotation.set(0.0, 0.22, 0.0);
  swordObj.scale.setScalar(0.88);
  scene.add(swordObj);

  // Industrial Relic Vending Machine right beside the Dragon Bars (matching ft-3!)
  vendObj.position.set(1.75, 0.0, -0.68);
  vendObj.rotation.y = -0.18;
  scene.add(vendObj);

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
  counterMesh.position.set(2.14, 0.56, -0.10);
  counterMesh.rotation.y = -0.18;
  scene.add(counterMesh);

  // Translucent Ghost Merchant floating on the far left
  ghostObj.position.set(-2.95, 0.35, -0.65);
  ghostObj.rotation.y = 0.42;
  ghostObj.scale.setScalar(0.92);
  scene.add(ghostObj);
}

window.__STAGE = 'rendering';
renderer.render(scene, camera);
window.__STAGE = 'done';
window.__RENDER_DONE = true;
} catch (err) { window.__ERR = String(err && err.stack || err); console.error('RENDER_ERR:', window.__ERR); }
