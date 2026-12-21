import * as THREE from './three.module.min.js';
window.__STAGE = 'start';
try {

const params = new URLSearchParams(location.search);
const view = params.get('view') || 'anvil';

const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
renderer.setSize(1280, 720);
renderer.setPixelRatio(1);
renderer.toneMapping = THREE.ACESFilmicToneMapping;
renderer.toneMappingExposure = 1.22;
renderer.shadowMap.enabled = false;
renderer.shadowMap.type = THREE.PCFSoftShadowMap;
document.body.appendChild(renderer.domElement);

const scene = new THREE.Scene();
scene.background = new THREE.Color(0x060505);
scene.fog = new THREE.FogExp2(0x080606, 0.048);

const camera = new THREE.PerspectiveCamera(40, 1280 / 720, 0.05, 50);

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

function makeCanvasTex(w, h, drawFn, repeatX = 1, repeatY = 1) {
  const c = document.createElement('canvas');
  c.width = w; c.height = h;
  const ctx = c.getContext('2d');
  drawFn(ctx, w, h);
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  if (repeatX !== 1 || repeatY !== 1) {
    t.wrapS = t.wrapT = THREE.RepeatWrapping;
    t.repeat.set(repeatX, repeatY);
  }
  return t;
}

// Load Poly Haven CC0 PBR textures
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

// Procedural moody dark charcoal/slate forge stone blocks (matches ft-2 / ft-5 large rectangular blocks)
const forgeStoneTex = makeCanvasTex(1024, 512, (ctx, w, h) => {
  ctx.fillStyle = '#0d0b0a';
  ctx.fillRect(0, 0, w, h);
  const rows = 4;
  const cols = 4;
  const rowH = h / rows;
  const colW = w / cols;
  const mortar = 11;
  let seed = 1337;
  const rand = () => { seed = (seed * 16807) % 2147483647; return (seed - 1) / 2147483646; };

  for (let r = 0; r < rows; r++) {
    const offset = (r % 2) * (colW * 0.5);
    for (let c = -1; c <= cols; c++) {
      const bx = c * colW + offset + mortar * 0.5;
      const by = r * rowH + mortar * 0.5;
      const bw = colW - mortar;
      const bh = rowH - mortar;
      const v = 74 + Math.floor(rand() * 24);
      const warm = Math.floor(rand() * 9);
      ctx.fillStyle = `rgb(${v + warm}, ${v + Math.floor(warm * 0.55)}, ${v - 3})`;
      ctx.fillRect(bx, by, bw, bh);

      // Subtle bevel highlight top/left & deep shadow bottom/right
      ctx.fillStyle = 'rgba(255,244,228,0.08)';
      ctx.fillRect(bx, by, bw, 5);
      ctx.fillRect(bx, by, 4, bh);
      ctx.fillStyle = 'rgba(0,0,0,0.34)';
      ctx.fillRect(bx, by + bh - 7, bw, 7);
      ctx.fillRect(bx + bw - 6, by, 6, bh);

      // Subtle porous stone grain speckles
      for (let s = 0; s < 60; s++) {
        const sx = bx + rand() * bw;
        const sy = by + rand() * bh;
        const sr = 2 + rand() * 8;
        ctx.fillStyle = rand() > 0.5 ? 'rgba(255,248,238,0.04)' : 'rgba(0,0,0,0.09)';
        ctx.fillRect(sx, sy, sr, sr * 0.75);
      }
    }
  }
}, 2.4, 1.8);

// v9: chiseled / speckled gray-white quarry stone (isotropic mineral grain, micro-pitting,
// chisel tooling marks and block seams — no directional streaks, so it never reads as wood grain)
const carvedStoneTex = makeCanvasTex(1024, 1024, (ctx, w, h) => {
  let seed = 20261221;
  const rand = () => { seed = (seed * 16807) % 2147483647; return (seed - 1) / 2147483646; };
  const img = ctx.createImageData(w, h);
  const d = img.data;
  // smooth low-frequency value noise (isotropic blotches)
  const GW = 16, GH = 16;
  const grid = new Float32Array((GW + 1) * (GH + 1));
  for (let i = 0; i < grid.length; i++) grid[i] = rand();
  const smooth = t => t * t * (3 - 2 * t);
  const noise = (x, y) => {
    const gx = x / w * GW, gy = y / h * GH;
    const x0 = Math.floor(gx), y0 = Math.floor(gy);
    const fx = smooth(gx - x0), fy = smooth(gy - y0);
    const g = (ix, iy) => grid[(iy % GH) * (GW + 1) + (ix % GW)] ;
    const a0 = g(x0, y0), b0 = g(x0 + 1, y0), c0 = g(x0, y0 + 1), d0 = g(x0 + 1, y0 + 1);
    return (a0 * (1 - fx) + b0 * fx) * (1 - fy) + (c0 * (1 - fx) + d0 * fx) * fy;
  };
  for (let y = 0; y < h; y++) {
    for (let x = 0; x < w; x++) {
      const n = noise(x, y);
      const grain = (rand() - 0.5) * 16;
      const v = 168 + (n - 0.5) * 26 + grain;
      const i = (y * w + x) * 4;
      d[i] = v + 2; d[i + 1] = v + 1; d[i + 2] = v - 3; d[i + 3] = 255;
    }
  }
  ctx.putImageData(img, 0, 0);

  // mineral speckles: dark biotite flecks & pale quartz grains
  for (let i = 0; i < 9000; i++) {
    const x = rand() * w, y = rand() * h;
    const r = 0.8 + rand() * 2.2;
    const t = rand();
    ctx.fillStyle = t < 0.42 ? 'rgba(52,50,48,0.30)' : t < 0.8 ? 'rgba(236,234,228,0.34)' : 'rgba(120,108,96,0.26)';
    ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.fill();
  }
  // micro-pitting: small round pits with a lit lower lip
  for (let i = 0; i < 1400; i++) {
    const x = rand() * w, y = rand() * h;
    const r = 1.6 + rand() * 3.6;
    ctx.fillStyle = 'rgba(40,38,36,0.34)';
    ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.fill();
    ctx.strokeStyle = 'rgba(240,238,232,0.28)';
    ctx.lineWidth = 1;
    ctx.beginPath(); ctx.arc(x, y + 0.6, r, 0.15 * Math.PI, 0.85 * Math.PI); ctx.stroke();
  }
  // chisel tooling: short, randomly oriented chisel nicks (isotropic, never long streaks)
  ctx.lineCap = 'round';
  for (let i = 0; i < 900; i++) {
    const x = rand() * w, y = rand() * h;
    const ang = rand() * Math.PI * 2;
    const len = 5 + rand() * 11;
    const dx = Math.cos(ang) * len * 0.5, dy = Math.sin(ang) * len * 0.5;
    ctx.strokeStyle = 'rgba(58,56,52,0.22)';
    ctx.lineWidth = 1.6 + rand() * 1.4;
    ctx.beginPath(); ctx.moveTo(x - dx, y - dy); ctx.lineTo(x + dx, y + dy); ctx.stroke();
    ctx.strokeStyle = 'rgba(238,236,230,0.20)';
    ctx.lineWidth = 1.2;
    ctx.beginPath(); ctx.moveTo(x - dx, y - dy + 2); ctx.lineTo(x + dx, y + dy + 2); ctx.stroke();
  }
  // ashlar block seams (mortar joints) with chiseled edges: 2x2 blocks, wrapped
  const seam = (vertical) => {
    for (const t of [0, 0.5, 1]) {
      ctx.fillStyle = 'rgba(46,44,42,0.55)';
      if (vertical) ctx.fillRect(t * w - 3, 0, 6, h); else ctx.fillRect(0, t * h - 3, w, 6);
      ctx.fillStyle = 'rgba(232,230,224,0.30)';
      if (vertical) ctx.fillRect(t * w + 3, 0, 2.5, h); else ctx.fillRect(0, t * h + 3, w, 2.5);
    }
  };
  seam(true); seam(false);
});
carvedStoneTex.wrapS = carvedStoneTex.wrapT = THREE.RepeatWrapping;

// v9: planar box-projection UVs (in world units) so stone textures keep uniform texel density
// on long/thin faces instead of being stretched into wood-like streaks.
function applyBoxProjectionUVs(root, unitsPerTile = 0.9) {
  root.updateMatrixWorld(true);
  const inv = new THREE.Matrix4().copy(root.matrixWorld).invert();
  root.traverse(o => {
    if (!o.isMesh || !o.geometry || !o.geometry.attributes.position) return;
    const geo = o.geometry.index ? o.geometry.toNonIndexed() : o.geometry.clone();
    const pos = geo.attributes.position;
    const m = new THREE.Matrix4().multiplyMatrices(inv, o.matrixWorld);
    const nm = new THREE.Matrix3().getNormalMatrix(m);
    const uv = new Float32Array(pos.count * 2);
    const P = [new THREE.Vector3(), new THREE.Vector3(), new THREE.Vector3()];
    for (let i = 0; i < pos.count; i += 3) {
      for (let k = 0; k < 3; k++) P[k].fromBufferAttribute(pos, i + k).applyMatrix4(m);
      const n = new THREE.Vector3().subVectors(P[1], P[0]).cross(new THREE.Vector3().subVectors(P[2], P[0]));
      if (n.lengthSq() < 1e-14 && geo.attributes.normal) n.fromBufferAttribute(geo.attributes.normal, i).applyMatrix3(nm);
      const ax = Math.abs(n.x), ay = Math.abs(n.y), az = Math.abs(n.z);
      for (let k = 0; k < 3; k++) {
        const p = P[k];
        let u, v;
        if (az >= ax && az >= ay) { u = p.x; v = p.y; }
        else if (ax >= ay) { u = p.z; v = p.y; }
        else { u = p.x; v = p.z; }
        uv[(i + k) * 2] = u / unitsPerTile;
        uv[(i + k) * 2 + 1] = v / unitsPerTile;
      }
    }
    geo.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
    o.geometry = geo;
  });
}

// v9: dark weathered cast-iron / gunmetal — cool neutral gray, isotropic pitting & hammer scale,
// no warm rust streaks (the rusty metal_albedo read as pale wood grain on the anvil front facets).
const castIronTex = makeCanvasTex(512, 512, (ctx, w, h) => {
  let seed = 777;
  const rand = () => { seed = (seed * 16807) % 2147483647; return (seed - 1) / 2147483646; };
  ctx.fillStyle = '#8c9098';
  ctx.fillRect(0, 0, w, h);
  for (let i = 0; i < 2600; i++) {
    const x = rand() * w, y = rand() * h, r = 2 + rand() * 9;
    ctx.fillStyle = rand() > 0.5 ? 'rgba(220,224,232,0.05)' : 'rgba(20,22,28,0.08)';
    ctx.beginPath(); ctx.ellipse(x, y, r, r * (0.7 + rand() * 0.3), rand() * Math.PI, 0, Math.PI * 2); ctx.fill();
  }
  for (let i = 0; i < 5000; i++) {
    const x = rand() * w, y = rand() * h;
    ctx.fillStyle = rand() > 0.5 ? 'rgba(230,234,240,0.10)' : 'rgba(10,12,16,0.16)';
    ctx.fillRect(x, y, 1 + rand() * 2, 1 + rand() * 2);
  }
  for (let i = 0; i < 700; i++) {
    const x = rand() * w, y = rand() * h, r = 1.2 + rand() * 2.6;
    ctx.fillStyle = 'rgba(8,9,12,0.30)';
    ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.fill();
  }
});
castIronTex.wrapS = castIronTex.wrapT = THREE.RepeatWrapping;

window.__STAGE = 'textures_loaded';
const mats = {
  brick: new THREE.MeshStandardMaterial({
    map: forgeStoneTex, normalMap: brickNor, roughnessMap: brickRough,
    color: new THREE.Color(0xa69d95), roughness: 0.92, metalness: 0.04, normalScale: new THREE.Vector2(0.75, 0.75)
  }),
  dragonWallBrick: new THREE.MeshStandardMaterial({
    map: forgeStoneTex, normalMap: brickNor, roughnessMap: brickRough,
    color: new THREE.Color(0x5c473b), roughness: 0.94, metalness: 0.04, normalScale: new THREE.Vector2(0.95, 0.95)
  }),
  carvedStone: new THREE.MeshStandardMaterial({
    map: carvedStoneTex,
    color: new THREE.Color(0xb8b5ae), roughness: 0.92, metalness: 0.03
  }),
  wood: new THREE.MeshStandardMaterial({
    map: woodDiff, normalMap: woodNor, roughnessMap: woodRough,
    color: new THREE.Color(0x3a2a1e), roughness: 0.86, metalness: 0.04, normalScale: new THREE.Vector2(1.0, 1.0)
  }),
  metal: new THREE.MeshStandardMaterial({
    map: metalDiff, normalMap: metalNor, roughnessMap: metalRough,
    color: new THREE.Color(0x34373e), roughness: 0.56, metalness: 0.62, normalScale: new THREE.Vector2(0.85, 0.85)
  }),
  anvilIron: new THREE.MeshStandardMaterial({
    map: castIronTex,
    color: new THREE.Color(0x3b3f47), roughness: 0.74, metalness: 0.58
  }),
  hammerIron: new THREE.MeshStandardMaterial({
    map: metalDiff, normalMap: metalNor, roughnessMap: metalRough,
    color: new THREE.Color(0x3d414a), roughness: 0.44, metalness: 0.74, normalScale: new THREE.Vector2(0.65, 0.65)
  }),
  hammerHandle: new THREE.MeshStandardMaterial({
    map: woodDiff, normalMap: woodNor, roughnessMap: woodRough,
    color: new THREE.Color(0x34241a), roughness: 0.84, metalness: 0.04, normalScale: new THREE.Vector2(0.85, 0.85)
  }),
  hammerLeather: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0x7c4426), roughness: 0.68, metalness: 0.14
  }),
  matteIronBar: new THREE.MeshStandardMaterial({
    map: metalDiff, normalMap: metalNor,
    color: new THREE.Color(0x282b32), roughness: 0.74, metalness: 0.34, normalScale: new THREE.Vector2(0.4, 0.4)
  }),
  altarWood: new THREE.MeshStandardMaterial({
    map: woodDiff, normalMap: woodNor, roughnessMap: woodRough,
    color: new THREE.Color(0x2a2420), roughness: 0.84, metalness: 0.05, normalScale: new THREE.Vector2(0.55, 0.55)
  }),
  blade: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0xd0d8e4), roughness: 0.28, metalness: 0.72
  }),
  brass: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0xc89640), roughness: 0.34, metalness: 0.62
  }),
  dark_iron: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0x222429), roughness: 0.58, metalness: 0.52
  }),
  oak: new THREE.MeshStandardMaterial({
    color: new THREE.Color(0x4a3828), roughness: 0.82, metalness: 0.04
  }),
  dark_wood: new THREE.MeshStandardMaterial({
    map: woodDiff, normalMap: woodNor, roughnessMap: woodRough,
    color: new THREE.Color(0x2e1f14), roughness: 0.88, metalness: 0.02
  }),
};

// Lightweight OBJ loader preserving material groups (usemtl)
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

// Helper: camera-space bottom-left Gold HUD with clean safe margins (matches ft-1 / ft-2 / ft-5)
function addBottomLeftGoldHud(goldAmtStr) {
  const goldTex = makeCanvasTex(360, 88, (ctx, w, h) => {
    ctx.clearRect(0, 0, w, h);
    const cx = 34, cy = h / 2, r = 21;
    ctx.beginPath(); ctx.arc(cx, cy, r, 0, Math.PI * 2);
    ctx.fillStyle = '#e8bd42'; ctx.fill();
    ctx.strokeStyle = '#996d18'; ctx.lineWidth = 3.5; ctx.stroke();
    ctx.beginPath(); ctx.arc(cx, cy, r - 6, 0, Math.PI * 2);
    ctx.strokeStyle = '#f8e082'; ctx.lineWidth = 2; ctx.stroke();
    // Tiny hammer silhouette inside coin
    ctx.fillStyle = '#6d470e';
    ctx.fillRect(cx - 8, cy - 8, 16, 6);
    ctx.fillRect(cx - 2.5, cy - 3, 5, 13);
    // Amount
    ctx.textAlign = 'left';
    ctx.textBaseline = 'middle';
    ctx.font = 'bold 42px sans-serif';
    const n = Number(goldAmtStr);
    const label = Number.isFinite(n) ? n.toLocaleString('en-US') : String(goldAmtStr);
    ctx.strokeStyle = 'rgba(0,0,0,0.75)';
    ctx.lineWidth = 6;
    ctx.strokeText(label, 68, h / 2 + 2);
    ctx.fillStyle = '#ffffff';
    ctx.fillText(label, 68, h / 2 + 2);
  });
  const hud = new THREE.Mesh(
    new THREE.PlaneGeometry(0.35, 0.086),
    new THREE.MeshBasicMaterial({ map: goldTex, transparent: true, depthWrite: false, depthTest: false, side: THREE.DoubleSide })
  );
  // Camera-space at z=-1.15: generous left & bottom margin (never clipped!)
  const halfH = Math.tan(THREE.MathUtils.degToRad(camera.fov * 0.5)) * 1.15;
  const halfW = halfH * (1280 / 720);
  hud.position.set(-halfW + 0.21, -halfH + 0.068, -1.15);
  camera.add(hud);
  if (!scene.children.includes(camera)) scene.add(camera);
}

// Room enclosure (back wall + floor)
const backWall = new THREE.Mesh(
  new THREE.PlaneGeometry(14, 6),
  view === 'dragon' ? mats.dragonWallBrick : mats.brick
);
backWall.position.set(0, 2.2, -1.45);
backWall.receiveShadow = true;
scene.add(backWall);

const floor = new THREE.Mesh(new THREE.PlaneGeometry(14, 10), mats.dragonWallBrick);
floor.rotation.x = -Math.PI / 2;
floor.position.set(0, 0, 1.5);
floor.receiveShadow = true;
scene.add(floor);

if (view === 'anvil') {
  // === VIEW 1: ANVIL FORGING STATION (tight 1:1 framing matching ft-2.jpg & ft-5.jpg!) ===
  camera.fov = 39;
  camera.updateProjectionMatrix();
  camera.position.set(0.06, 1.67, 2.15);
  camera.lookAt(0.05, 1.51, -0.35);

  // Moody dungeon forge lighting — warm amber on dark slate stone blocks, cool steel rim on cast-iron anvil & hammer
  scene.add(new THREE.AmbientLight(0x36302c, 1.30));
  scene.add(new THREE.HemisphereLight(0xe4d4c0, 0x1c1816, 1.05));

  const keyLight = new THREE.PointLight(0xffbe82, 4.4, 8.5, 1.5);
  keyLight.position.set(-0.35, 2.38, 1.35);
  scene.add(keyLight);

  const warmWallBounce = new THREE.PointLight(0xff9c54, 3.8, 7.5, 1.45);
  warmWallBounce.position.set(0.65, 1.92, 0.55);
  scene.add(warmWallBounce);

  // Cool metallic rim light so cast-iron anvil & hammer head read crisply as dark forged gunmetal
  const steelRim = new THREE.PointLight(0xc2d4ec, 4.2, 5.5, 1.4);
  steelRim.position.set(1.15, 2.18, 1.45);
  scene.add(steelRim);

  const anvilFrontFill = new THREE.PointLight(0x9aaec8, 2.6, 4.0, 1.5);
  anvilFrontFill.position.set(-0.15, 1.55, 1.25);
  scene.add(anvilFrontFill);

  const leftSoftFill = new THREE.PointLight(0xeadac4, 2.4, 6.0, 1.5);
  leftSoftFill.position.set(-1.60, 2.25, 0.45);
  scene.add(leftSoftFill);

  const swordForm = params.get('sword') || 'decent_iron_sword';
  const [anvilObj, hammerObj] = await Promise.all([
    loadOBJ('/Models/Anvil.obj', { metal: mats.anvilIron, wood: mats.dark_wood }),
    loadOBJ('/Models/Hammer.obj', { metal: mats.hammerIron, wood: mats.hammerHandle, brass: mats.hammerLeather })
  ]);

  anvilObj.position.set(0.0, 0.0, 0.0);
  anvilObj.scale.setScalar(1.08);
  applyBoxProjectionUVs(anvilObj, 0.55);
  scene.add(anvilObj);

  // Painted 2D sword sprite resting on top of the dark cast-iron anvil
  const swordTex = await loadTex('/Textures/Swords/' + swordForm + '.png', true, 1, 1, false);
  swordTex.wrapS = swordTex.wrapT = THREE.ClampToEdgeWrapping;
  swordTex.center.set(0.5, 0.5);
  swordTex.rotation = -Math.PI / 2;
  swordTex.needsUpdate = true;
  const swordMat = new THREE.MeshBasicMaterial({
    map: swordTex, transparent: true, alphaTest: 0.08, side: THREE.DoubleSide, depthWrite: false
  });
  const wideForms = /coffin|tombstone|citadel|fortress|yggdrasil|tree_that|graveyard|uprooted|gears_of_ruin|continent|mountain/;
  const midForms = /coral|jaw|scythe|whale|kraken|gate_torn|double_plated/;
  let bladeLen = 1.66;
  let bladeWid = 0.58;
  if (wideForms.test(swordForm)) { bladeLen = 1.68; bladeWid = 0.80; }
  else if (midForms.test(swordForm)) { bladeLen = 1.72; bladeWid = 0.86; }
  else if (/iron_sword|worn_sword|refined_sword|biting_blade|angry_hunk|awakening_blade/.test(swordForm)) {
    bladeLen = 1.60; bladeWid = 0.70;
  }
  const swordGeo = new THREE.PlaneGeometry(bladeLen, bladeWid);
  const swordObj = new THREE.Mesh(swordGeo, swordMat);
  swordObj.rotation.x = -Math.PI / 2 + 0.52;
  swordObj.rotation.z = -0.05;
  const anvilTopY = 1.24;
  swordObj.position.set(-0.04, anvilTopY + 0.04, 0.14);
  scene.add(swordObj);

  const isFrenzy = params.get('frenzy') === '1';
  const isRainbow = params.get('rainbow') === '1';

  if (isRainbow) {
    const cols = [0xff66cc, 0x66ffcc, 0xffee66, 0x88aaff, 0xff8844];
    cols.forEach((c, i) => {
      const L = new THREE.PointLight(c, 0.85, 2.2, 1.5);
      L.position.set(-0.25 + i * 0.18, 1.48 + (i % 2) * 0.06, 0.52);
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

    // Compact, clean GREAT / 2.5x label positioned cleanly BELOW the probability board edge (matches ft-5.jpg)
    const greatTex = makeCanvasTex(512, 110, (gctx, w, h) => {
      gctx.clearRect(0, 0, w, h);
      gctx.textAlign = 'center';
      gctx.textBaseline = 'middle';
      gctx.font = '600 44px sans-serif';
      gctx.strokeStyle = 'rgba(20,12,30,0.65)';
      gctx.lineWidth = 7;
      gctx.strokeText('GREAT / 2.5x', w / 2, h / 2);
      gctx.fillStyle = '#e5d4ff';
      gctx.fillText('GREAT / 2.5x', w / 2, h / 2);
    });
    const greatLabel = new THREE.Mesh(
      new THREE.PlaneGeometry(0.60, 0.13),
      new THREE.MeshBasicMaterial({ map: greatTex, transparent: true, depthWrite: false, side: THREE.DoubleSide })
    );
    greatLabel.position.set(0.02, 1.50, 0.44);
    greatLabel.rotation.x = -0.10;
    scene.add(greatLabel);
  }

  // Right-side Relic Trigger Icons + Floating Value Popups on Frenzy / Coral scene (matches ft-5.jpg!)
  if (isFrenzy || params.get('relics') === '1') {
    const relicPopupTex = makeCanvasTex(480, 420, (ctx, w, h) => {
      ctx.clearRect(0, 0, w, h);

      const drawVal = (text, x, y, fill, size = 40) => {
        ctx.textAlign = 'left';
        ctx.textBaseline = 'middle';
        ctx.font = `bold ${size}px sans-serif`;
        ctx.strokeStyle = 'rgba(10, 8, 6, 0.88)';
        ctx.lineWidth = 7;
        ctx.lineJoin = 'round';
        ctx.strokeText(text, x, y);
        ctx.fillStyle = fill;
        ctx.fillText(text, x, y);
      };

      // 1. Top Relic: Forged Double-Ring Charm + "+638,468 G"
      const y1 = 76;
      ctx.save();
      ctx.beginPath(); ctx.arc(64, y1, 34, 0, Math.PI * 2);
      ctx.fillStyle = 'rgba(20, 18, 16, 0.76)'; ctx.fill();
      ctx.strokeStyle = 'rgba(170, 155, 140, 0.6)'; ctx.lineWidth = 2.5; ctx.stroke();
      ctx.strokeStyle = '#8a8480'; ctx.lineWidth = 5;
      ctx.beginPath(); ctx.arc(54, y1 - 2, 14, 0, Math.PI * 2); ctx.stroke();
      ctx.beginPath(); ctx.arc(74, y1 - 2, 14, 0, Math.PI * 2); ctx.stroke();
      ctx.strokeStyle = '#d4a66a'; ctx.lineWidth = 6; ctx.lineCap = 'round';
      ctx.beginPath(); ctx.moveTo(46, y1 + 10); ctx.lineTo(80, y1 - 12); ctx.stroke();
      ctx.restore();
      drawVal('+638,468 G', 112, y1, '#ffdc78', 38);

      // 2. Middle Relic: Iron Stamp / Pedestal Charm + "+130 G"
      const y2 = 212;
      ctx.save();
      ctx.beginPath(); ctx.arc(64, y2, 34, 0, Math.PI * 2);
      ctx.fillStyle = 'rgba(20, 18, 16, 0.76)'; ctx.fill();
      ctx.strokeStyle = 'rgba(170, 155, 140, 0.6)'; ctx.lineWidth = 2.5; ctx.stroke();
      ctx.fillStyle = '#8b6f4e';
      ctx.fillRect(42, y2 + 8, 44, 14);
      ctx.fillStyle = '#5a606c';
      ctx.fillRect(58, y2 - 14, 12, 22);
      ctx.beginPath(); ctx.arc(64, y2 - 16, 9, 0, Math.PI * 2);
      ctx.fillStyle = '#78808e'; ctx.fill();
      ctx.restore();
      drawVal('+130 G', 112, y2, '#ffdc78', 36);

      // 3. Bottom Relic: Crimson Carapace / Claw Charm + "×1.2"
      const y3 = 344;
      ctx.save();
      ctx.beginPath(); ctx.arc(64, y3, 34, 0, Math.PI * 2);
      ctx.fillStyle = 'rgba(20, 18, 16, 0.76)'; ctx.fill();
      ctx.strokeStyle = 'rgba(185, 140, 225, 0.65)'; ctx.lineWidth = 2.5; ctx.stroke();
      ctx.fillStyle = '#c9381e';
      ctx.beginPath(); ctx.ellipse(64, y3 + 2, 16, 20, 0, 0, Math.PI * 2); ctx.fill();
      ctx.strokeStyle = '#24120c'; ctx.lineWidth = 3;
      for (const dy of [-8, 0, 8]) {
        ctx.beginPath(); ctx.moveTo(49, y3 + dy); ctx.lineTo(79, y3 + dy); ctx.stroke();
      }
      ctx.strokeStyle = '#f2e4c8'; ctx.lineWidth = 5; ctx.lineCap = 'round';
      ctx.beginPath(); ctx.arc(46, y3 + 10, 10, Math.PI * 0.5, Math.PI * 1.6); ctx.stroke();
      ctx.beginPath(); ctx.arc(82, y3 + 10, 10, -Math.PI * 0.6, Math.PI * 0.5); ctx.stroke();
      ctx.restore();
      drawVal('×1.2', 112, y3, '#dec4ff', 40);
    });
    const relicPopupMesh = new THREE.Mesh(
      new THREE.PlaneGeometry(0.66, 0.58),
      new THREE.MeshBasicMaterial({ map: relicPopupTex, transparent: true, depthWrite: false, side: THREE.DoubleSide })
    );
    relicPopupMesh.position.set(0.86, 1.38, 0.42);
    relicPopupMesh.rotation.y = -0.08;
    scene.add(relicPopupMesh);
  }

  // Heavy dark cast-iron blacksmith hammer grounded solidly on right horn of anvil (matches ft-2.jpg!)
  hammerObj.position.set(0.98, 1.38, 0.24);
  hammerObj.rotation.set(0.14, -0.36, -0.50);
  hammerObj.scale.setScalar(1.26);
  scene.add(hammerObj);

  // Wall-mounted Probability Blackboard (exact Steam ForgeTax ft-2 / ft-5 layout!)
  const boardTex = makeCanvasTex(1024, 560, (ctx, w, h) => {
    ctx.clearRect(0, 0, w, h);
    const cut = 18;
    ctx.beginPath();
    ctx.moveTo(cut, 0); ctx.lineTo(w - cut, 0);
    ctx.lineTo(w, cut); ctx.lineTo(w, h - cut);
    ctx.lineTo(w - cut, h); ctx.lineTo(cut, h);
    ctx.lineTo(0, h - cut); ctx.lineTo(0, cut);
    ctx.closePath();
    ctx.fillStyle = 'rgba(30, 24, 20, 0.93)';
    ctx.fill();
    ctx.strokeStyle = 'rgba(110, 96, 82, 0.55)';
    ctx.lineWidth = 4;
    ctx.stroke();

    const formLabel = (params.get('label') || '还算好用的铁剑');
    const formLevel = (params.get('level') || '+12');

    ctx.textAlign = 'left';
    ctx.fillStyle = '#f6f2eb';
    ctx.font = 'bold 52px sans-serif';
    ctx.fillText(formLabel, 44, 78);
    ctx.textAlign = 'right';
    ctx.fillStyle = '#f5e2a8';
    ctx.font = 'bold 52px sans-serif';
    ctx.fillText(formLevel, w - 44, 78);

    ctx.textAlign = 'left';
    ctx.fillStyle = '#a49b90';
    ctx.font = 'bold 21px sans-serif';
    ctx.fillText('TRIBUTE VALUE', 44, 124);

    ctx.fillStyle = '#c89eff';
    ctx.font = 'bold 29px sans-serif';
    ctx.fillText('GREAT +2', 44, 166);

    const TICKETS = {
      6:  [347,93,156,342,62, 3645],
      12: [505,71,118,259,47, 41519],
      21: [639,52,86,189,34, 1596123],
    };
    const lvNum = parseInt(String(formLevel).replace(/[^0-9]/g,''), 10) || 12;
    const baseRow = TICKETS[lvNum] || TICKETS[12];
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
      greatBonus = Math.round(tribute - tribute / greatMult);
      multLabel = greatMult.toFixed(greatMult % 1 === 0 ? 1 : (Math.round(greatMult * 100) % 10 === 0 ? 1 : 2)) + 'x';
    }
    ctx.fillStyle = '#e8e0d4';
    ctx.font = 'bold 23px sans-serif';
    if (showGreat) {
      ctx.fillText('+' + greatBonus.toLocaleString('en-US') + ' G  ·  ' + multLabel, 44, 212);
    }

    ctx.textAlign = 'right';
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 70px sans-serif';
    ctx.fillText(tribute.toLocaleString('en-US') + ' G', w - 44, 162);

    const chargeParam = params.get('charge');
    const charge = isFrenzy ? 10 : (chargeParam !== null ? parseInt(chargeParam, 10) : (lvNum >= 21 ? 10 : 1));
    ctx.fillStyle = isFrenzy ? '#80f5a8' : '#c8c0b4';
    ctx.font = 'bold 22px sans-serif';
    ctx.fillText(isFrenzy ? '3.1s  ·  10 / 10' : (charge + ' / 10'), w - 44, 202);
    const cellW = 20, cellH = 14, gap = 6;
    const totalCellsW = 10 * cellW + 9 * gap;
    const cellStartX = w - 44 - totalCellsW;
    for (let i = 0; i < 10; i++) {
      ctx.fillStyle = i < charge ? (isFrenzy ? '#ffc252' : '#ff9d3b') : '#3a322c';
      if (isFrenzy) { ctx.shadowColor = '#ffaa33'; ctx.shadowBlur = 10; }
      ctx.fillRect(cellStartX + i * (cellW + gap), 216, cellW, cellH);
      ctx.shadowBlur = 0;
    }

    const cols = [
      { label: '破坏', pct: pct(row[0]), color: '#ff6a5c', w: row[0]/sum },
      { label: '损伤', pct: pct(row[1]), color: '#ffa852', w: row[1]/sum },
      { label: '维持', pct: pct(row[2]), color: '#9ee67e', w: row[2]/sum },
      { label: '成功', pct: pct(row[3]), color: '#7ad4ff', w: row[3]/sum },
      { label: '大成功', pct: pct(row[4]), color: '#e0b0ff', w: row[4]/sum },
    ];

    const colW = (w - 88) / 5;
    cols.forEach((c, idx) => {
      const lx = 44 + colW * idx + 12;
      ctx.fillStyle = c.color;
      ctx.fillRect(lx, 260, colW - 24, 5);
    });

    if (isFrenzy) {
      ctx.textAlign = 'center';
      ctx.fillStyle = '#5ef29a';
      ctx.shadowColor = '#28d874';
      ctx.shadowBlur = 14;
      ctx.font = 'bold 42px sans-serif';
      ctx.fillText('FRENZY', w / 2, 276);
      ctx.shadowBlur = 0;
    }

    ctx.textAlign = 'center';
    cols.forEach((c, idx) => {
      const cx = 44 + colW * (idx + 0.5);
      ctx.fillStyle = c.color;
      ctx.font = 'bold 25px sans-serif';
      ctx.fillText(c.label, cx, 326);
      ctx.fillStyle = '#fff8f0';
      ctx.font = 'bold 46px sans-serif';
      ctx.fillText(c.pct, cx, 386);
    });

    let bx = 44;
    const totalW = w - 88;
    const barY = 474;
    cols.forEach(c => {
      const sw = totalW * c.w;
      if (sw < 0.5) return;
      ctx.fillStyle = c.color;
      ctx.shadowColor = c.color;
      ctx.shadowBlur = 14;
      ctx.fillRect(bx, barY, Math.max(2, sw - 1), 7);
      bx += sw;
    });
    ctx.shadowBlur = 0;
  });

  const boardMesh = new THREE.Mesh(
    new THREE.PlaneGeometry(1.86, 1.01),
    new THREE.MeshBasicMaterial({ map: boardTex, transparent: true })
  );
  boardMesh.position.set(0.06, 1.98, -0.96);
  scene.add(boardMesh);

  // Crisp, cleanly aligned 7-column x 5-row Paper Calendar for Days 1-30 (all 7 columns 100% inside viewport!)
  const currentDay = parseInt(params.get('day') || '29', 10);
  const calTex = makeCanvasTex(700, 760, (ctx, w, h) => {
    ctx.fillStyle = '#dfd3be';
    ctx.fillRect(0, 0, w, h);

    let seed = 9001;
    const rand = () => { seed = (seed * 16807) % 2147483647; return (seed - 1) / 2147483646; };
    for (let i = 0; i < 650; i++) {
      ctx.fillStyle = rand() > 0.5 ? 'rgba(255,252,244,0.10)' : 'rgba(90,72,50,0.06)';
      ctx.fillRect(rand() * w, rand() * h, 3 + rand() * 8, 2 + rand() * 6);
    }

    const shL = ctx.createLinearGradient(0, 0, 56, 0);
    shL.addColorStop(0, 'rgba(60,46,32,0.28)');
    shL.addColorStop(1, 'rgba(60,46,32,0)');
    ctx.fillStyle = shL;
    ctx.fillRect(0, 0, 56, h);

    const shB = ctx.createLinearGradient(0, h - 48, 0, h);
    shB.addColorStop(0, 'rgba(60,46,32,0)');
    shB.addColorStop(1, 'rgba(60,46,32,0.22)');
    ctx.fillStyle = shB;
    ctx.fillRect(0, h - 48, w, 48);

    const padX = 28;
    const padTop = 34;
    const cellW = (w - padX * 2) / 7;
    const cellH = (h - padTop - 32) / 5;

    ctx.strokeStyle = 'rgba(110,95,78,0.18)';
    ctx.lineWidth = 1.5;
    for (let r = 0; r <= 5; r++) {
      const y = padTop + r * cellH;
      ctx.beginPath(); ctx.moveTo(padX, y); ctx.lineTo(w - padX, y); ctx.stroke();
    }
    for (let c = 0; c <= 7; c++) {
      const x = padX + c * cellW;
      ctx.beginPath(); ctx.moveTo(x, padTop); ctx.lineTo(x, padTop + 5 * cellH); ctx.stroke();
    }

    const drawBlueScale = (cx, cy) => {
      ctx.save();
      ctx.strokeStyle = '#1c52a8';
      ctx.fillStyle = '#1c52a8';
      ctx.lineWidth = 3.2;
      ctx.lineCap = 'round';
      ctx.lineJoin = 'round';
      ctx.beginPath();
      ctx.moveTo(cx, cy - 14); ctx.lineTo(cx, cy + 16);
      ctx.moveTo(cx - 12, cy + 16); ctx.lineTo(cx + 12, cy + 16);
      ctx.stroke();
      ctx.beginPath();
      ctx.moveTo(cx - 22, cy - 8); ctx.lineTo(cx + 22, cy - 8);
      ctx.stroke();
      for (const px of [cx - 20, cx + 20]) {
        ctx.beginPath();
        ctx.moveTo(px, cy - 8);
        ctx.lineTo(px - 8, cy + 5);
        ctx.lineTo(px + 8, cy + 5);
        ctx.closePath();
        ctx.stroke();
      }
      ctx.restore();
    };

    for (let day = 1; day <= 30; day++) {
      const idx = day - 1;
      const r = Math.floor(idx / 7);
      const c = idx % 7;
      const cx = padX + c * cellW + cellW * 0.5;
      const cellTop = padTop + r * cellH;
      const numY = cellTop + (day === 1 ? 66 : 52);

      if (day === 1) {
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillStyle = '#a82218';
        ctx.font = 'bold 21px Georgia, serif';
        ctx.fillText('START', cx, cellTop + 26);
      }

      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillStyle = '#2d241b';
      ctx.font = 'bold 38px Georgia, serif';
      ctx.fillText(String(day), cx, numY);

      if (day % 3 === 0) {
        drawBlueScale(cx, cellTop + cellH - 30);
      }

      if (day < currentDay) {
        ctx.save();
        ctx.strokeStyle = 'rgba(176, 28, 20, 0.86)';
        ctx.lineWidth = 4.5;
        ctx.lineCap = 'round';
        ctx.beginPath();
        ctx.moveTo(cx - 24, numY - 22);
        ctx.lineTo(cx + 24, numY + 24);
        ctx.moveTo(cx + 22, numY - 24);
        ctx.lineTo(cx - 24, numY + 22);
        ctx.stroke();
        ctx.restore();
      } else if (day === currentDay) {
        ctx.save();
        ctx.strokeStyle = '#b01c14';
        ctx.lineWidth = 4.2;
        ctx.beginPath();
        ctx.ellipse(cx, numY, 31, 28, -0.1, 0, Math.PI * 2);
        ctx.stroke();
        ctx.restore();
      }
    }
  });

  const calMesh = new THREE.Mesh(
    new THREE.PlaneGeometry(0.92, 1.00),
    new THREE.MeshStandardMaterial({ map: calTex, roughness: 0.92, metalness: 0.0 })
  );
  // Fully inside upper-left viewport so START and Day 1..30 are all crisp & unclipped!
  calMesh.position.set(-1.38, 2.02, -1.04);
  calMesh.rotation.z = 0.07;
  calMesh.rotation.y = 0.05;
  scene.add(calMesh);

  addBottomLeftGoldHud(params.get('gold') || '12000');

} else {
  // === VIEW 2: DRAGON EYE ALTAR (matches ft-1.jpg!) ===
  camera.fov = 40;
  camera.updateProjectionMatrix();
  camera.position.set(-0.56, 1.48, 2.52);
  camera.lookAt(-0.74, 1.38, -0.78);

  scene.add(new THREE.AmbientLight(0x2c2927, 1.15));
  scene.add(new THREE.HemisphereLight(0xe0d6c8, 0x181514, 0.92));

  const overheadWarm = new THREE.PointLight(0xffe0ba, 3.8, 9.0, 1.55);
  overheadWarm.position.set(-0.55, 2.55, 1.70);
  scene.add(overheadWarm);

  // Subtle front cool fill so dark matte iron bars & side rivets read cleanly against black void
  const barRim = new THREE.PointLight(0xaab4c4, 1.9, 6.0, 1.6);
  barRim.position.set(-0.95, 1.65, 1.35);
  scene.add(barRim);

  // Tight crimson eye glow inside the alcove (doesn't wash out the gray-white stone lintel!)
  const dragonGlow = new THREE.PointLight(0xff2610, 1.6, 2.6, 1.9);
  dragonGlow.position.set(-1.05, 1.76, -0.92);
  scene.add(dragonGlow);

  const bellKey = new THREE.PointLight(0xffd290, 3.2, 4.2, 1.6);
  bellKey.position.set(-1.65, 1.35, 0.95);
  scene.add(bellKey);

  const vendBayLight = new THREE.PointLight(0xffe6a8, 3.6, 4.5, 1.5);
  vendBayLight.position.set(1.05, 1.78, 0.45);
  scene.add(vendBayLight);

  const barsObj = await loadOBJ('/Models/DragonBars.obj', {
    brick: mats.carvedStone,    // Weathered gray-white carved stone window frame (zero wood grain!)
    wood: mats.altarWood,       // Clean dark charcoal-wood tribute counter
    metal: mats.matteIronBar    // Dark matte/satin forged iron bars (zero chrome glare!)
  });

  // Pitch-black dragon alcove behind DragonBars
  const voidBox = new THREE.Mesh(
    new THREE.PlaneGeometry(2.3, 2.2),
    new THREE.MeshBasicMaterial({ color: 0x000000 })
  );
  voidBox.position.set(-1.05, 1.62, -1.16);
  scene.add(voidBox);

  // Angled Menacing Slit-Pupil Dragon Eye with dark iris veining & deep glow (matches ft-1.jpg!)
  const eyeTex = makeCanvasTex(768, 384, (ctx, w, h) => {
    ctx.fillStyle = '#000000';
    ctx.fillRect(0, 0, w, h);

    ctx.save();
    ctx.translate(w / 2, h / 2);
    ctx.rotate(-0.12);

    const aura = ctx.createRadialGradient(0, 0, 20, 0, 0, 290);
    aura.addColorStop(0, 'rgba(255, 70, 20, 0.30)');
    aura.addColorStop(0.65, 'rgba(140, 14, 5, 0.12)');
    aura.addColorStop(1, 'rgba(0, 0, 0, 0)');
    ctx.fillStyle = aura;
    ctx.fillRect(-w/2, -h/2, w, h);

    ctx.beginPath();
    ctx.moveTo(-290, 8);
    ctx.bezierCurveTo(-150, -135, 130, -125, 290, -10);
    ctx.bezierCurveTo(135, 118, -145, 128, -290, 8);
    ctx.closePath();
    ctx.clip();

    const irisGrad = ctx.createRadialGradient(0, -6, 18, 0, 0, 275);
    irisGrad.addColorStop(0.0, '#ff9840');
    irisGrad.addColorStop(0.28, '#f04e1a');
    irisGrad.addColorStop(0.62, '#a81c0c');
    irisGrad.addColorStop(0.88, '#460804');
    irisGrad.addColorStop(1.0, '#100201');
    ctx.fillStyle = irisGrad;
    ctx.fillRect(-310, -160, 620, 320);

    let seed = 777;
    const rand = () => { seed = (seed * 16807) % 2147483647; return (seed - 1) / 2147483646; };
    for (let i = 0; i < 64; i++) {
      const ang = (i / 64) * Math.PI * 2 + (rand() - 0.5) * 0.08;
      const r0 = 32 + rand() * 35;
      const r1 = 155 + rand() * 130;
      ctx.strokeStyle = `rgba(32, 4, 2, ${0.18 + rand() * 0.24})`;
      ctx.lineWidth = 1.6 + rand() * 3.0;
      ctx.beginPath();
      ctx.moveTo(Math.cos(ang) * r0, Math.sin(ang) * r0 * 0.55);
      const midA = ang + (rand() - 0.5) * 0.14;
      ctx.quadraticCurveTo(
        Math.cos(midA) * (r0 + r1) * 0.5,
        Math.sin(midA) * (r0 + r1) * 0.28,
        Math.cos(ang) * r1,
        Math.sin(ang) * r1 * 0.52
      );
      ctx.stroke();
    }

    const lidGrad = ctx.createLinearGradient(0, -135, 0, -10);
    lidGrad.addColorStop(0, 'rgba(0,0,0,0.72)');
    lidGrad.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = lidGrad;
    ctx.fillRect(-310, -150, 620, 150);

    ctx.shadowColor = '#ff5a18';
    ctx.shadowBlur = 12;
    ctx.fillStyle = '#040000';
    ctx.beginPath();
    ctx.moveTo(0, -112);
    ctx.bezierCurveTo(22, -48, 22, 48, 0, 112);
    ctx.bezierCurveTo(-22, 48, -22, -48, 0, -112);
    ctx.closePath();
    ctx.fill();
    ctx.shadowBlur = 0;

    ctx.restore();
  });

  const eyePlane = new THREE.Mesh(
    new THREE.PlaneGeometry(1.18, 0.56),
    new THREE.MeshBasicMaterial({ map: eyeTex, transparent: true })
  );
  eyePlane.position.set(-1.08, 1.78, -1.04);
  scene.add(eyePlane);

  barsObj.traverse(o => { if (o.isMesh && o.material === mats.carvedStone) applyBoxProjectionUVs(o, 0.9); });
  barsObj.position.set(-1.05, 0.0, -0.78);
  scene.add(barsObj);

  // Carved gray-white stone top lintel & side jamb caps matching ft-1.jpg
  const topLintel = new THREE.Mesh(new THREE.BoxGeometry(2.58, 0.34, 0.44), mats.carvedStone);
  topLintel.position.set(-1.05, 2.52, -0.68);
  applyBoxProjectionUVs(topLintel, 0.9);
  scene.add(topLintel);

  // Right stone pillar with 3 bold RED dragon-rage claw scratch marks (matches ft-1.jpg!)
  const rightPillar = new THREE.Mesh(new THREE.BoxGeometry(0.38, 2.75, 0.44), mats.carvedStone);
  rightPillar.position.set(0.36, 1.38, -0.68);
  applyBoxProjectionUVs(rightPillar, 0.9);
  scene.add(rightPillar);

  const clawTex = makeCanvasTex(256, 720, (ctx, w, h) => {
    ctx.clearRect(0, 0, w, h);
    let seed = 31337;
    const rand = () => { seed = (seed * 16807) % 2147483647; return (seed - 1) / 2147483646; };

    // One fierce tapered gouge: wide torn entry at the upper-left, narrowing to a sharp ripped tip
    // at the lower-right, with jagged torn edges.
    const gouge = (x0, y0, x1, y1, wStart, bend) => {
      const dx = x1 - x0, dy = y1 - y0;
      const len = Math.hypot(dx, dy);
      const tx = dx / len, ty = dy / len;
      const nx = -ty, ny = tx;
      const N = 26;
      const left = [], right = [];
      for (let i = 0; i <= N; i++) {
        const t = i / N;
        const cx = x0 + dx * t + nx * bend * Math.sin(Math.PI * t);
        const cy = y0 + dy * t + ny * bend * Math.sin(Math.PI * t);
        const prof = Math.pow(1 - t, 0.75) * (0.55 + 0.45 * Math.min(1, t * 6));
        const jagL = (i === 0 || i === N) ? 0 : (rand() - 0.5) * wStart * 0.55 * (1 - t * 0.6);
        const jagR = (i === 0 || i === N) ? 0 : (rand() - 0.5) * wStart * 0.55 * (1 - t * 0.6);
        const wl = Math.max(0, wStart * 0.5 * prof + jagL);
        const wr = Math.max(0, wStart * 0.5 * prof + jagR);
        left.push([cx + nx * wl, cy + ny * wl]);
        right.push([cx - nx * wr, cy - ny * wr]);
      }
      ctx.beginPath();
      ctx.moveTo(left[0][0], left[0][1]);
      for (const p of left.slice(1)) ctx.lineTo(p[0], p[1]);
      for (const p of right.slice().reverse()) ctx.lineTo(p[0], p[1]);
      ctx.closePath();
    };

    const drawGouge = (x0, y0, x1, y1, wStart, bend) => {
      // dark torn stone lip / gouged inner shadow, offset up-left
      ctx.save();
      ctx.translate(-2.5, -3.0);
      gouge(x0, y0, x1, y1, wStart * 1.25, bend);
      ctx.fillStyle = 'rgba(28,6,5,0.78)';
      ctx.fill();
      ctx.restore();
      // deep crimson body
      gouge(x0, y0, x1, y1, wStart, bend);
      ctx.fillStyle = '#b3160f';
      ctx.fill();
      // brighter raw red core, narrower
      gouge(x0 + 2, y0 + 1, x1 - 4, y1 - 2, wStart * 0.48, bend);
      ctx.fillStyle = '#e8301f';
      ctx.fill();
      // hot highlight streak near the entry
      gouge(x0 + 6, y0 + 2, x0 + (x1 - x0) * 0.55, y0 + (y1 - y0) * 0.55, wStart * 0.18, bend);
      ctx.fillStyle = 'rgba(255,118,84,0.75)';
      ctx.fill();
    };

    // 3 stacked dragon-rage claw marks, each 3 jagged tapered slashes raking down-right (ft-1.jpg)
    const marks = [
      { cy: 118, rot: -0.06, s: 1.00 },
      { cy: 352, rot: 0.05,  s: 0.96 },
      { cy: 584, rot: -0.03, s: 1.02 },
    ];
    for (const m of marks) {
      ctx.save();
      ctx.translate(w * 0.5, m.cy);
      ctx.rotate(m.rot);
      ctx.scale(m.s, m.s);
      drawGouge(-92, -78, 62, 6, 19, 5);
      drawGouge(-104, -34, 84, 58, 23, -4);
      drawGouge(-86, 14, 50, 96, 17, 6);
      ctx.restore();
    }
  });
  const clawPlane = new THREE.Mesh(
    new THREE.PlaneGeometry(0.30, 1.02),
    new THREE.MeshBasicMaterial({ map: clawTex, transparent: true, depthWrite: false })
  );
  clawPlane.position.set(0.36, 1.88, -0.452);
  scene.add(clawPlane);

  // Smooth high-segment (64 radial segments) Brass Desk Bell on left of clean altar counter (matches ft-1.jpg!)
  const bellGroup = new THREE.Group();
  const basePts = [
    new THREE.Vector2(0.00, 0.00),
    new THREE.Vector2(0.22, 0.00),
    new THREE.Vector2(0.23, 0.025),
    new THREE.Vector2(0.20, 0.055),
    new THREE.Vector2(0.185, 0.06),
    new THREE.Vector2(0.00, 0.06),
  ];
  const bellBase = new THREE.Mesh(
    new THREE.LatheGeometry(basePts, 64),
    new THREE.MeshStandardMaterial({ color: 0x16171a, roughness: 0.78, metalness: 0.25 })
  );
  bellGroup.add(bellBase);

  const domePts = [
    new THREE.Vector2(0.195, 0.048),
    new THREE.Vector2(0.185, 0.09),
    new THREE.Vector2(0.155, 0.145),
    new THREE.Vector2(0.105, 0.198),
    new THREE.Vector2(0.055, 0.228),
    new THREE.Vector2(0.025, 0.236),
    new THREE.Vector2(0.00, 0.238),
  ];
  const bellDome = new THREE.Mesh(
    new THREE.LatheGeometry(domePts, 64),
    new THREE.MeshStandardMaterial({ color: 0xc9943e, roughness: 0.30, metalness: 0.66 })
  );
  bellGroup.add(bellDome);

  const plungerPts = [
    new THREE.Vector2(0.00, 0.234),
    new THREE.Vector2(0.024, 0.234),
    new THREE.Vector2(0.024, 0.258),
    new THREE.Vector2(0.036, 0.262),
    new THREE.Vector2(0.036, 0.285),
    new THREE.Vector2(0.028, 0.292),
    new THREE.Vector2(0.00, 0.294),
  ];
  const bellPlunger = new THREE.Mesh(
    new THREE.LatheGeometry(plungerPts, 48),
    new THREE.MeshStandardMaterial({ color: 0x1a1c20, roughness: 0.42, metalness: 0.58 })
  );
  bellGroup.add(bellPlunger);

  bellGroup.position.set(-1.72, 0.63, 0.08);
  bellGroup.scale.setScalar(1.06);
  scene.add(bellGroup);

  // Clean right-edge Vending Machine / Shop Corner peeking into far right (matches ft-1.jpg!)
  const vendGroup = new THREE.Group();
  const vendHousingMat = new THREE.MeshStandardMaterial({ color: 0x1d1f23, roughness: 0.64, metalness: 0.42 });
  const vendTrimMat = new THREE.MeshStandardMaterial({ color: 0x3b3834, roughness: 0.78, metalness: 0.22 });

  // Main dark charcoal cabinet body
  const vendBody = new THREE.Mesh(new THREE.BoxGeometry(1.15, 2.35, 0.78), vendHousingMat);
  vendBody.position.set(0, 1.18, 0);
  vendGroup.add(vendBody);

  // Upper hood overhang
  const vendHood = new THREE.Mesh(new THREE.BoxGeometry(1.22, 0.18, 0.88), vendHousingMat);
  vendHood.position.set(0, 2.12, 0.05);
  vendGroup.add(vendHood);

  // Mid counter ledge
  const vendLedge = new THREE.Mesh(new THREE.BoxGeometry(1.22, 0.12, 0.92), vendTrimMat);
  vendLedge.position.set(0, 1.24, 0.08);
  vendGroup.add(vendLedge);

  // Warm-lit recessed glass display bay
  const vendBayTex = makeCanvasTex(256, 256, (ctx, w, h) => {
    const grd = ctx.createLinearGradient(0, 0, 0, h);
    grd.addColorStop(0.0, '#fff2c0');
    grd.addColorStop(0.12, '#969a88');
    grd.addColorStop(0.45, '#596259');
    grd.addColorStop(1.0, '#2b302b');
    ctx.fillStyle = grd;
    ctx.fillRect(0, 0, w, h);
    ctx.strokeStyle = '#181a1c';
    ctx.lineWidth = 14;
    ctx.strokeRect(7, 7, w - 14, h - 14);
  });
  const vendBayPlane = new THREE.Mesh(
    new THREE.PlaneGeometry(0.96, 0.72),
    new THREE.MeshBasicMaterial({ map: vendBayTex })
  );
  vendBayPlane.position.set(0, 1.66, 0.40);
  vendGroup.add(vendBayPlane);

  // Lower coin-slot panel with glowing orange sword icon (matches ft-1.jpg bottom-right!)
  const slotTex = makeCanvasTex(256, 128, (ctx, w, h) => {
    ctx.fillStyle = '#141312';
    ctx.fillRect(0, 0, w, h);
    ctx.strokeStyle = '#8a7250';
    ctx.lineWidth = 6;
    ctx.strokeRect(4, 4, w - 8, h - 8);
    // Glowing orange sword icon
    ctx.fillStyle = '#ff6a28';
    ctx.beginPath();
    ctx.moveTo(62, 22); ctx.lineTo(72, 58); ctx.lineTo(62, 86); ctx.lineTo(52, 58); ctx.closePath();
    ctx.fill();
    ctx.fillRect(48, 72, 28, 7);
    ctx.fillRect(58, 79, 8, 18);
    // Metallic slot trim bar
    ctx.fillStyle = '#d4a65a';
    ctx.fillRect(108, 66, 112, 7);
  });
  const slotPlane = new THREE.Mesh(
    new THREE.PlaneGeometry(0.58, 0.25),
    new THREE.MeshBasicMaterial({ map: slotTex })
  );
  slotPlane.position.set(-0.12, 0.84, 0.405);
  vendGroup.add(slotPlane);

  // Coin return slot box above the sword icon
  const coinSlotBox = new THREE.Mesh(new THREE.BoxGeometry(0.46, 0.14, 0.14), vendTrimMat);
  coinSlotBox.position.set(-0.12, 1.06, 0.42);
  vendGroup.add(coinSlotBox);

  // Positioned cleanly to the RIGHT of the stone pillar so it peeks into the right ~17% of the viewport!
  vendGroup.position.set(1.26, 0.0, -0.44);
  vendGroup.rotation.y = -0.10;
  scene.add(vendGroup);

  addBottomLeftGoldHud(params.get('gold') || '0');
}

window.__STAGE = 'rendering';
renderer.render(scene, camera);
window.__STAGE = 'done';
window.__RENDER_DONE = true;
} catch (err) { window.__ERR = String(err && err.stack || err); console.error('RENDER_ERR:', window.__ERR); }
