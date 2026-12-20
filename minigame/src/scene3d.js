'use strict';

const DATA = require('./data');

function createProceduralTexture(platform, size, drawFn) {
  const c = platform.createOffscreenCanvas(size, size);
  if (!c) return null;
  const ctx = c.getContext('2d');
  drawFn(ctx, size);
  return c;
}

function getSwordPalette(level) {
  if (level >= 30) {
    return { blade: 0xfff8dc, emissive: 0xfacc15, emIntensity: 1.05, guard: 0xfde047, grip: 0x7c2d12, gem: 0xffffff, rough: 0.14, metal: 0.96, aura: true };
  }
  if (level >= 20) {
    return { blade: 0xf0abfc, emissive: 0xc026d3, emIntensity: 0.72, guard: 0xf43f5e, grip: 0x3b0764, gem: 0xfde047, rough: 0.18, metal: 0.94, aura: true };
  }
  if (level >= 15) {
    return { blade: 0xfde68a, emissive: 0xea580c, emIntensity: 0.58, guard: 0xf59e0b, grip: 0x451a03, gem: 0xfef08a, rough: 0.2, metal: 0.94, aura: false };
  }
  if (level >= 10) {
    return { blade: 0x93c5fd, emissive: 0x2563eb, emIntensity: 0.45, guard: 0x38bdf8, grip: 0x1e293b, gem: 0x7dd3fc, rough: 0.22, metal: 0.92, aura: false };
  }
  if (level >= 5) {
    return { blade: 0xdbeafe, emissive: 0x3b82f6, emIntensity: 0.16, guard: 0xd97706, grip: 0x451a03, gem: 0x38bdf8, rough: 0.28, metal: 0.9, aura: false };
  }
  return { blade: 0x9ca3af, emissive: 0x000000, emIntensity: 0.0, guard: 0x78716c, grip: 0x442817, gem: 0x94a3b8, rough: 0.46, metal: 0.82, aura: false };
}

class WorkshopScene3D {
  constructor(THREE, platform, view, engine) {
    this.THREE = THREE;
    this.platform = platform;
    this.view = view;
    this.engine = engine;
    this.time = 0;

    // WebGLRenderer on main screen canvas
    this.renderer = new THREE.WebGLRenderer({
      canvas: view.canvas,
      antialias: true,
      alpha: false,
      powerPreference: 'high-performance'
    });
    this.renderer.setSize(view.screenW, view.screenH, false);
    this.renderer.setPixelRatio(view.dpr);
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.28;
    this.renderer.outputEncoding = THREE.sRGBEncoding;
    this.renderer.autoClear = false;

    this.scene = new THREE.Scene();
    this.scene.background = new THREE.Color(0x161218);
    this.scene.fog = new THREE.FogExp2(0x161218, 0.042);

    this.aspect = view.screenW / Math.max(1, view.screenH);
    this.camera = new THREE.PerspectiveCamera(50, this.aspect, 0.1, 60);
    this.baseFov = 50;

    // Station camera presets (all inside open room center)
    this.stations = {
      forge:   { pos: new THREE.Vector3(0.0, 2.75, 4.10),  look: new THREE.Vector3(0.0, 1.48, -0.05) },
      furnace: { pos: new THREE.Vector3(-1.35, 2.42, 1.85), look: new THREE.Vector3(-4.65, 1.42, -0.85) },
      altar:   { pos: new THREE.Vector3(5.05, 2.78, 3.05),  look: new THREE.Vector3(4.98, 1.68, -2.55) },
      relics:  { pos: new THREE.Vector3(0.45, 2.35, 2.80),  look: new THREE.Vector3(-5.20, 1.92, 2.80) },
      boss:    { pos: new THREE.Vector3(4.80, 2.38, -0.10), look: new THREE.Vector3(4.80, 2.22, -5.85) }
    };
    this.currentStation = 'forge';
    this.camPos = this.stations.forge.pos.clone();
    this.camLook = this.stations.forge.look.clone();
    this.camera.position.copy(this.camPos);
    this.camera.lookAt(this.camLook);

    this.raycaster = new THREE.Raycaster();
    this.pickables = [];

    // Dynamic animation state
    this.hammerPhase = 0; // 0 = idle, >0 animating
    this.hammerSpeed = 1.0;
    this.impactFlash = 0;
    this.preheatAnim = 0;
    this.bellSwing = 0;
    this.bellVel = 0;
    this.dragonRoarAnim = 0;
    this.bossSlashPhase = 0;
    this.bossUltimateSlash = false;
    this.localShake = 0;
    this.localShakeMag = 0;

    // Pools
    this.sparks = [];
    this.embers = [];
    this.shards = [];
    this.shockwaves = [];

    this._initTextures();
    this._initLights();
    this._buildWorkshopRoom();
    this._buildAnvilStation();
    this._buildFurnaceStation();
    this._buildAltarAndDragonStation();
    this._buildRelicStation();
    this._buildBossFirstPersonSword();
    this._initParticles();
    this._initHudCompositor();
  }

  _initTextures() {
    const THREE = this.THREE;
    const stoneCanvas = createProceduralTexture(this.platform, 128, (ctx, s) => {
      ctx.fillStyle = '#312b36';
      ctx.fillRect(0, 0, s, s);
      const rows = 4;
      const rh = s / rows;
      for (let r = 0; r < rows; r++) {
        const cols = 3;
        const cw = s / cols;
        const offset = (r % 2) * (cw * 0.5);
        for (let c = -1; c <= cols; c++) {
          const shade = 44 + ((r * 13 + c * 29) & 15);
          ctx.fillStyle = 'rgb(' + shade + ',' + (shade - 4) + ',' + (shade + 5) + ')';
          ctx.fillRect(c * cw + offset + 2, r * rh + 2, cw - 4, rh - 4);
        }
      }
      ctx.strokeStyle = '#1b171f';
      ctx.lineWidth = 2;
      for (let r = 0; r < rows; r++) {
        ctx.beginPath();
        ctx.moveTo(0, r * rh);
        ctx.lineTo(s, r * rh);
        ctx.stroke();
      }
    });
    this.stoneTex = stoneCanvas ? new THREE.CanvasTexture(stoneCanvas) : null;
    if (this.stoneTex) {
      this.stoneTex.wrapS = THREE.RepeatWrapping;
      this.stoneTex.wrapT = THREE.RepeatWrapping;
      this.stoneTex.repeat.set(4, 2);
      this.stoneTex.encoding = THREE.sRGBEncoding;
    }

    const woodCanvas = createProceduralTexture(this.platform, 128, (ctx, s) => {
      ctx.fillStyle = '#472c1b';
      ctx.fillRect(0, 0, s, s);
      for (let i = 0; i < 24; i++) {
        ctx.fillStyle = i % 2 === 0 ? 'rgba(30,15,8,0.28)' : 'rgba(120,76,44,0.18)';
        ctx.fillRect(0, i * (s / 24), s, 3);
      }
      ctx.strokeStyle = '#24140a';
      ctx.lineWidth = 2;
      ctx.strokeRect(1, 1, s - 2, s - 2);
    });
    this.woodTex = woodCanvas ? new THREE.CanvasTexture(woodCanvas) : null;
    if (this.woodTex) {
      this.woodTex.wrapS = THREE.RepeatWrapping;
      this.woodTex.wrapT = THREE.RepeatWrapping;
      this.woodTex.encoding = THREE.sRGBEncoding;
    }

    const glowCanvas = createProceduralTexture(this.platform, 64, (ctx, s) => {
      const g = ctx.createRadialGradient(s / 2, s / 2, 1, s / 2, s / 2, s / 2);
      g.addColorStop(0, 'rgba(255,255,255,1)');
      g.addColorStop(0.35, 'rgba(255,220,130,0.85)');
      g.addColorStop(1, 'rgba(255,120,20,0)');
      ctx.fillStyle = g;
      ctx.fillRect(0, 0, s, s);
    });
    this.glowTex = glowCanvas ? new THREE.CanvasTexture(glowCanvas) : null;
  }

  _initLights() {
    const THREE = this.THREE;
    this.hemiLight = new THREE.HemisphereLight(0x9fb4e0, 0x3f291c, 0.92);
    this.scene.add(this.hemiLight);

    this.keyLight = new THREE.DirectionalLight(0xffe4bd, 0.95);
    this.keyLight.position.set(3.5, 7.5, 5.5);
    this.scene.add(this.keyLight);

    this.rimLight = new THREE.DirectionalLight(0x6e98e8, 0.5);
    this.rimLight.position.set(-5.0, 5.0, -5.0);
    this.scene.add(this.rimLight);

    // Station local PointLights
    this.anvilLight = new THREE.PointLight(0xffaa44, 2.2, 12, 1.5);
    this.anvilLight.position.set(0.3, 2.9, 1.1);
    this.scene.add(this.anvilLight);

    this.furnaceLight = new THREE.PointLight(0xff6418, 3.8, 16, 1.4);
    this.furnaceLight.position.set(-3.8, 1.85, -0.5);
    this.scene.add(this.furnaceLight);

    this.altarLight = new THREE.PointLight(0xffb866, 2.1, 13, 1.5);
    this.altarLight.position.set(4.8, 3.1, -0.8);
    this.scene.add(this.altarLight);

    this.dragonLight = new THREE.PointLight(0xff4018, 3.0, 12, 1.4);
    this.dragonLight.position.set(4.8, 2.5, -4.6);
    this.scene.add(this.dragonLight);

    this.relicLight = new THREE.PointLight(0xffd688, 2.8, 12, 1.5);
    this.relicLight.position.set(-3.2, 2.6, 2.8);
    this.scene.add(this.relicLight);
  }

  _buildWorkshopRoom() {
    const THREE = this.THREE;
    const floorMat = new THREE.MeshStandardMaterial({
      color: 0x3b3440,
      map: this.stoneTex,
      roughness: 0.88,
      metalness: 0.1
    });
    const floor = new THREE.Mesh(new THREE.PlaneGeometry(18, 16), floorMat);
    floor.rotation.x = -Math.PI / 2;
    this.scene.add(floor);

    const wallMat = new THREE.MeshStandardMaterial({
      color: 0x453d4c,
      map: this.stoneTex,
      roughness: 0.85,
      metalness: 0.08
    });

    // Back wall (left & center; right side opens into dragon cavern!)
    const backWallLeft = new THREE.Mesh(new THREE.BoxGeometry(10.5, 6.5, 0.5), wallMat);
    backWallLeft.position.set(-2.5, 3.25, -5.2);
    this.scene.add(backWallLeft);

    // Left wall
    const leftWall = new THREE.Mesh(new THREE.BoxGeometry(0.5, 6.5, 16), wallMat);
    leftWall.position.set(-7.2, 3.25, 0.5);
    this.scene.add(leftWall);

    // Right wall
    const rightWall = new THREE.Mesh(new THREE.BoxGeometry(0.5, 6.5, 16), wallMat);
    rightWall.position.set(7.6, 3.25, 0.5);
    this.scene.add(rightWall);

    // Timber beams & pillars for rich workshop silhouette
    const timberMat = new THREE.MeshStandardMaterial({
      color: 0x5c3a21,
      map: this.woodTex,
      roughness: 0.78,
      metalness: 0.05
    });
    const pillarPositions = [
      [-6.6, 3.0, -4.5], [-1.8, 3.0, -4.8], [2.4, 3.0, -4.8], [7.0, 3.0, -4.5],
      [-6.6, 3.0, 1.5], [7.0, 3.0, 1.5]
    ];
    for (let i = 0; i < pillarPositions.length; i++) {
      const p = pillarPositions[i];
      const pillar = new THREE.Mesh(new THREE.BoxGeometry(0.42, 6.2, 0.42), timberMat);
      pillar.position.set(p[0], p[1], p[2]);
      this.scene.add(pillar);
    }

    // Overhead rafters
    for (let z = -4.2; z <= 3.8; z += 2.6) {
      const beam = new THREE.Mesh(new THREE.BoxGeometry(15.0, 0.35, 0.32), timberMat);
      beam.position.set(0.2, 5.4, z);
      this.scene.add(beam);
    }

    // Decorative wall torches (warm glowing sconces)
    const torchPositions = [[-2.0, 2.7, -4.7], [1.9, 2.7, -4.7], [-6.7, 2.6, 0.3]];
    const ironMat = new THREE.MeshStandardMaterial({ color: 0x2c2c34, roughness: 0.4, metalness: 0.85 });
    const flameMat = new THREE.MeshBasicMaterial({ color: 0xffaa33 });
    this.wallFlames = [];
    for (let i = 0; i < torchPositions.length; i++) {
      const tp = torchPositions[i];
      const g = new THREE.Group();
      g.position.set(tp[0], tp[1], tp[2]);
      const holder = new THREE.Mesh(new THREE.CylinderGeometry(0.05, 0.03, 0.45, 6), ironMat);
      g.add(holder);
      const fl = new THREE.Mesh(new THREE.ConeGeometry(0.11, 0.32, 6), flameMat);
      fl.position.y = 0.32;
      g.add(fl);
      this.wallFlames.push(fl);
      this.scene.add(g);
    }

    // Background weapon rack on back wall behind anvil
    const rack = new THREE.Group();
    rack.position.set(0.0, 1.85, -4.85);
    const bar1 = new THREE.Mesh(new THREE.BoxGeometry(2.8, 0.14, 0.14), timberMat);
    bar1.position.y = 0.4;
    const bar2 = new THREE.Mesh(new THREE.BoxGeometry(2.8, 0.14, 0.14), timberMat);
    bar2.position.y = -0.35;
    rack.add(bar1, bar2);
    this.scene.add(rack);
  }

  // Reusable multi-part 3D Sword builder (blade + fuller + crossguard + grip + pommel + aura rings)
  _createSwordMesh(level, scale) {
    const THREE = this.THREE;
    const sc = scale || 1.0;
    const pal = getSwordPalette(level || 0);
    const group = new THREE.Group();

    const bladeMat = new THREE.MeshStandardMaterial({
      color: pal.blade,
      emissive: pal.emissive,
      emissiveIntensity: pal.emIntensity,
      roughness: pal.rough,
      metalness: pal.metal
    });
    const fullerMat = new THREE.MeshStandardMaterial({
      color: 0x1e293b,
      emissive: pal.emissive,
      emissiveIntensity: pal.emIntensity * 1.35,
      roughness: 0.3,
      metalness: 0.9
    });
    const guardMat = new THREE.MeshStandardMaterial({
      color: pal.guard,
      emissive: pal.emissive,
      emissiveIntensity: pal.emIntensity * 0.45,
      roughness: 0.28,
      metalness: 0.92
    });
    const gripMat = new THREE.MeshStandardMaterial({
      color: pal.grip,
      roughness: 0.85,
      metalness: 0.15
    });
    const gemMat = new THREE.MeshStandardMaterial({
      color: pal.gem,
      emissive: pal.gem,
      emissiveIntensity: 0.65,
      roughness: 0.1,
      metalness: 0.2
    });

    // Blade runs along +X from x = -0.22 to x = +0.78 (tip)
    const bladeMain = new THREE.Mesh(new THREE.BoxGeometry(0.84, 0.036, 0.115), bladeMat);
    bladeMain.position.set(0.24, 0, 0);
    group.add(bladeMain);

    // Beveled blade edges (subtle diamond cross-section feel)
    const bladeSpine = new THREE.Mesh(new THREE.BoxGeometry(0.82, 0.052, 0.048), bladeMat);
    bladeSpine.position.set(0.23, 0, 0);
    group.add(bladeSpine);

    // Recessed fuller (血槽)
    const fuller = new THREE.Mesh(new THREE.BoxGeometry(0.58, 0.056, 0.022), fullerMat);
    fuller.position.set(0.14, 0, 0);
    group.add(fuller);

    // Tapered triangular sword tip
    const tipGeo = new THREE.ConeGeometry(0.082, 0.24, 4);
    tipGeo.rotateZ(-Math.PI / 2);
    tipGeo.rotateX(Math.PI / 4);
    const tip = new THREE.Mesh(tipGeo, bladeMat);
    tip.scale.set(1.0, 0.36, 1.0);
    tip.position.set(0.77, 0, 0);
    group.add(tip);

    // Ornate Crossguard (护手)
    const guard = new THREE.Mesh(new THREE.BoxGeometry(0.075, 0.072, 0.34), guardMat);
    guard.position.set(-0.20, 0, 0);
    group.add(guard);

    const guardWing1 = new THREE.Mesh(new THREE.ConeGeometry(0.04, 0.11, 4), guardMat);
    guardWing1.rotation.x = Math.PI / 2;
    guardWing1.position.set(-0.18, 0, 0.21);
    const guardWing2 = new THREE.Mesh(new THREE.ConeGeometry(0.04, 0.11, 4), guardMat);
    guardWing2.rotation.x = -Math.PI / 2;
    guardWing2.position.set(-0.18, 0, -0.21);
    group.add(guardWing1, guardWing2);

    // Wrapped leather grip (剑柄)
    const grip = new THREE.Mesh(new THREE.CylinderGeometry(0.032, 0.036, 0.28, 8), gripMat);
    grip.rotation.z = Math.PI / 2;
    grip.position.set(-0.37, 0, 0);
    group.add(grip);

    // Grip metallic rings
    for (let r = 0; r < 3; r++) {
      const ring = new THREE.Mesh(new THREE.TorusGeometry(0.036, 0.008, 6, 12), guardMat);
      ring.rotation.y = Math.PI / 2;
      ring.position.set(-0.29 - r * 0.08, 0, 0);
      group.add(ring);
    }

    // Faceted Pommel (剑首)
    const pommel = new THREE.Mesh(new THREE.OctahedronGeometry(0.056, 0), guardMat);
    pommel.position.set(-0.54, 0, 0);
    group.add(pommel);

    const gem = new THREE.Mesh(new THREE.OctahedronGeometry(0.032, 0), gemMat);
    gem.position.set(-0.20, 0.042, 0);
    group.add(gem);

    // Orbiting divine aura rings for +20 / +30 blades
    const auraGroup = new THREE.Group();
    const auraMat = new THREE.MeshBasicMaterial({
      color: 0xfde047,
      transparent: true,
      opacity: 0.65
    });
    const auraRing1 = new THREE.Mesh(new THREE.TorusGeometry(0.18, 0.012, 8, 24), auraMat);
    auraRing1.rotation.y = Math.PI / 2;
    auraRing1.position.set(0.28, 0, 0);
    const auraRing2 = new THREE.Mesh(new THREE.TorusGeometry(0.14, 0.010, 8, 24), auraMat);
    auraRing2.rotation.y = Math.PI / 2;
    auraRing2.position.set(0.55, 0, 0);
    auraGroup.add(auraRing1, auraRing2);
    auraGroup.visible = pal.aura;
    group.add(auraGroup);

    group.scale.setScalar(sc);
    group.userData.mats = { bladeMat, fullerMat, guardMat, gripMat, gemMat, auraMat };
    group.userData.auraGroup = auraGroup;
    return group;
  }

  _updateSwordAppearance(swordMesh, sword, isFrenzy) {
    if (!swordMesh || !swordMesh.userData.mats) return;
    const THREE = this.THREE;
    const pal = getSwordPalette(sword ? sword.level : 0);
    const m = swordMesh.userData.mats;

    m.bladeMat.color.setHex(pal.blade);
    m.bladeMat.roughness = pal.rough;
    m.bladeMat.metalness = pal.metal;
    m.guardMat.color.setHex(pal.guard);
    m.gripMat.color.setHex(pal.grip);
    m.gemMat.color.setHex(pal.gem);
    m.gemMat.emissive.setHex(pal.gem);

    if (isFrenzy) {
      const pulse = 1.45 + Math.sin(this.time * 18) * 0.35;
      m.bladeMat.emissive.setHex(0xffb703);
      m.bladeMat.emissiveIntensity = pulse;
      m.fullerMat.emissive.setHex(0xfffbeb);
      m.fullerMat.emissiveIntensity = 1.8;
      swordMesh.userData.auraGroup.visible = true;
      m.auraMat.color.setHex(0xfde047);
    } else if (sword && sword.preheatLeft > 0) {
      const pulse = 0.85 + Math.sin(this.time * 6) * 0.25;
      m.bladeMat.emissive.setHex(0xff4500);
      m.bladeMat.emissiveIntensity = pulse;
      m.fullerMat.emissive.setHex(0xff9e00);
      m.fullerMat.emissiveIntensity = 1.25;
      swordMesh.userData.auraGroup.visible = pal.aura;
    } else {
      m.bladeMat.emissive.setHex(pal.emissive);
      m.bladeMat.emissiveIntensity = pal.emIntensity;
      m.fullerMat.emissive.setHex(pal.emissive);
      m.fullerMat.emissiveIntensity = pal.emIntensity * 1.35;
      swordMesh.userData.auraGroup.visible = pal.aura;
      m.auraMat.color.setHex(sword && sword.level >= 30 ? 0xfde047 : 0xe879f9);
    }

    if (swordMesh.userData.auraGroup.visible) {
      swordMesh.userData.auraGroup.rotation.x = this.time * (isFrenzy ? 6.0 : 2.2);
    }
  }

  _buildAnvilStation() {
    const THREE = this.THREE;
    this.anvilGroup = new THREE.Group();
    this.anvilGroup.userData.pickId = 'anvil';

    // Banded wooden stump
    const stumpMat = new THREE.MeshStandardMaterial({
      color: 0x5c3a21,
      map: this.woodTex,
      roughness: 0.85,
      metalness: 0.05
    });
    const hoopMat = new THREE.MeshStandardMaterial({
      color: 0x3b3f4a,
      roughness: 0.42,
      metalness: 0.85
    });
    const stump = new THREE.Mesh(new THREE.CylinderGeometry(0.56, 0.64, 0.96, 14), stumpMat);
    stump.position.y = 0.48;
    this.anvilGroup.add(stump);

    for (let h = 0; h < 2; h++) {
      const hoop = new THREE.Mesh(new THREE.CylinderGeometry(0.59 + h * 0.02, 0.59 + h * 0.02, 0.07, 16), hoopMat);
      hoop.position.y = 0.25 + h * 0.52;
      this.anvilGroup.add(hoop);
    }

    // Procedural multi-part 3D Anvil
    const anvilMat = new THREE.MeshStandardMaterial({
      color: 0x4b5563,
      roughness: 0.34,
      metalness: 0.88
    });
    const anvilTopMat = new THREE.MeshStandardMaterial({
      color: 0x71717a,
      roughness: 0.22,
      metalness: 0.94
    });

    const base = new THREE.Mesh(new THREE.BoxGeometry(0.92, 0.16, 0.54), anvilMat);
    base.position.y = 1.04;
    const waist = new THREE.Mesh(new THREE.BoxGeometry(0.56, 0.28, 0.36), anvilMat);
    waist.position.y = 1.26;
    const face = new THREE.Mesh(new THREE.BoxGeometry(1.12, 0.22, 0.48), anvilTopMat);
    face.position.set(0.06, 1.50, 0);

    // Conical Anvil Horn (left)
    const hornGeo = new THREE.ConeGeometry(0.16, 0.52, 10);
    hornGeo.rotateZ(Math.PI / 2);
    const horn = new THREE.Mesh(hornGeo, anvilMat);
    horn.position.set(-0.74, 1.51, 0);

    // Heel / Tail (right)
    const heel = new THREE.Mesh(new THREE.BoxGeometry(0.26, 0.14, 0.42), anvilMat);
    heel.position.set(0.68, 1.53, 0);

    this.anvilGroup.add(base, waist, face, horn, heel);

    // Invisible generous hit collider over anvil + sword for effortless tapping
    const hitBox = new THREE.Mesh(
      new THREE.BoxGeometry(1.9, 1.25, 1.1),
      new THREE.MeshBasicMaterial({ visible: false })
    );
    hitBox.position.set(0, 1.78, 0);
    this.anvilGroup.add(hitBox);

    this.scene.add(this.anvilGroup);
    this.pickables.push(this.anvilGroup);

    // Active 3D Sword resting on anvil face (y = 1.66)
    this.anvilSword = this._createSwordMesh(0, 1.12);
    this.anvilSword.position.set(-0.08, 1.66, 0.02);
    this.scene.add(this.anvilSword);

    // 3D Blacksmith Hammer pivot (held diagonally from right, heavy iron head poised above center of sword!)
    this.hammerPivot = new THREE.Group();
    this.hammerPivot.position.set(0.76, 2.32, 0.12);

    const handleMat = new THREE.MeshStandardMaterial({ color: 0x6b3e1f, roughness: 0.78, metalness: 0.08 });
    const headMat = new THREE.MeshStandardMaterial({ color: 0x374151, roughness: 0.26, metalness: 0.92 });
    const faceAccentMat = new THREE.MeshStandardMaterial({ color: 0xd1d5db, emissive: 0xf59e0b, emissiveIntensity: 0.22, roughness: 0.18, metalness: 0.95 });

    // Horizontal-diagonal handle extending from pivot (+0.15) to head (-0.65)
    const handle = new THREE.Mesh(new THREE.CylinderGeometry(0.036, 0.044, 0.96, 10), handleMat);
    handle.rotation.z = Math.PI / 2;
    handle.position.set(-0.24, 0, 0);
    // Heavy chamfered blacksmith hammerhead at left end (-0.66)
    const head = new THREE.Mesh(new THREE.BoxGeometry(0.24, 0.34, 0.24), headMat);
    head.position.set(-0.66, 0, 0);
    const strikePad = new THREE.Mesh(new THREE.BoxGeometry(0.26, 0.06, 0.25), faceAccentMat);
    strikePad.position.set(-0.66, -0.17, 0);
    const topCap = new THREE.Mesh(new THREE.BoxGeometry(0.20, 0.05, 0.20), faceAccentMat);
    topCap.position.set(-0.66, 0.18, 0);

    this.hammerPivot.add(handle, head, strikePad, topCap);
    this.hammerBaseRotZ = -0.34; // Tilted slightly upward at rest
    this.hammerPivot.rotation.z = this.hammerBaseRotZ;
    this.scene.add(this.hammerPivot);
  }

  _buildFurnaceStation() {
    const THREE = this.THREE;
    this.furnaceGroup = new THREE.Group();
    this.furnaceGroup.position.set(-4.8, 0, -1.0);
    this.furnaceGroup.rotation.y = Math.PI * 0.36;
    this.furnaceGroup.userData.pickId = 'furnace';

    const stoneMat = new THREE.MeshStandardMaterial({ color: 0x443c48, map: this.stoneTex, roughness: 0.88, metalness: 0.08 });
    const darkIronMat = new THREE.MeshStandardMaterial({ color: 0x26262e, roughness: 0.42, metalness: 0.88 });

    // Stone plinth & hearth base
    const base = new THREE.Mesh(new THREE.BoxGeometry(2.3, 1.15, 1.6), stoneMat);
    base.position.y = 0.575;
    this.furnaceGroup.add(base);

    // Side stone columns
    const colL = new THREE.Mesh(new THREE.BoxGeometry(0.42, 1.65, 1.55), stoneMat);
    colL.position.set(-0.92, 1.95, 0);
    const colR = new THREE.Mesh(new THREE.BoxGeometry(0.42, 1.65, 1.55), stoneMat);
    colR.position.set(0.92, 1.95, 0);
    const back = new THREE.Mesh(new THREE.BoxGeometry(1.6, 1.65, 0.35), stoneMat);
    back.position.set(0, 1.95, -0.62);
    const lintel = new THREE.Mesh(new THREE.BoxGeometry(2.45, 0.45, 1.65), stoneMat);
    lintel.position.set(0, 2.95, 0);
    const chimney = new THREE.Mesh(new THREE.CylinderGeometry(0.62, 1.05, 2.4, 6), darkIronMat);
    chimney.position.set(0, 4.35, -0.1);
    this.furnaceGroup.add(colL, colR, back, lintel, chimney);

    // Glowing coal bed
    this.coalMeshes = [];
    const coalMat = new THREE.MeshStandardMaterial({
      color: 0x2b120c,
      emissive: 0xff3b00,
      emissiveIntensity: 1.4,
      roughness: 0.9
    });
    this.coalMat = coalMat;
    const coalBed = new THREE.Mesh(new THREE.BoxGeometry(1.42, 0.16, 1.05), coalMat);
    coalBed.position.set(0, 1.18, 0.05);
    this.furnaceGroup.add(coalBed);

    for (let i = 0; i < 14; i++) {
      const coal = new THREE.Mesh(new THREE.DodecahedronGeometry(0.11 + (i % 3) * 0.04, 0), coalMat);
      coal.position.set(-0.55 + (i % 5) * 0.27, 1.26 + (i % 2) * 0.04, -0.22 + Math.floor(i / 5) * 0.26);
      this.furnaceGroup.add(coal);
      this.coalMeshes.push(coal);
    }

    // Multi-layered 3D flame cones
    this.furnaceFlames = [];
    const outerFlameMat = new THREE.MeshBasicMaterial({ color: 0xff5500, transparent: true, opacity: 0.85 });
    const innerFlameMat = new THREE.MeshBasicMaterial({ color: 0xffdd44, transparent: true, opacity: 0.92 });
    const flameOffsets = [[-0.38, 0.05], [-0.14, -0.1], [0.05, 0.08], [0.28, -0.05], [0.46, 0.06]];
    for (let i = 0; i < flameOffsets.length; i++) {
      const fo = flameOffsets[i];
      const f1 = new THREE.Mesh(new THREE.ConeGeometry(0.18, 0.68 + (i % 2) * 0.22, 6), outerFlameMat);
      f1.position.set(fo[0], 1.56, fo[1]);
      const f2 = new THREE.Mesh(new THREE.ConeGeometry(0.10, 0.42, 6), innerFlameMat);
      f2.position.set(fo[0], 1.46, fo[1]);
      this.furnaceGroup.add(f1, f2);
      this.furnaceFlames.push({ outer: f1, inner: f2, phase: i * 1.3 });
    }

    // Front iron grate rim
    const grateBar = new THREE.Mesh(new THREE.BoxGeometry(1.5, 0.08, 0.08), darkIronMat);
    grateBar.position.set(0, 1.32, 0.68);
    this.furnaceGroup.add(grateBar);

    // Preheating sword inside furnace
    this.furnaceSword = this._createSwordMesh(0, 0.95);
    this.furnaceSword.position.set(0, 1.46, 0.85);
    this.furnaceSword.rotation.y = Math.PI / 2;
    this.furnaceSword.visible = false;
    this.furnaceGroup.add(this.furnaceSword);

    // Generous pick collider
    const hitBox = new THREE.Mesh(new THREE.BoxGeometry(2.5, 2.8, 1.8), new THREE.MeshBasicMaterial({ visible: false }));
    hitBox.position.set(0, 1.6, 0.1);
    this.furnaceGroup.add(hitBox);

    this.scene.add(this.furnaceGroup);
    this.pickables.push(this.furnaceGroup);
  }

  _buildAltarAndDragonStation() {
    const THREE = this.THREE;
    // Tribute Altar at (4.8, 0, -2.2)
    this.altarGroup = new THREE.Group();
    this.altarGroup.position.set(4.8, 0, -2.2);
    this.altarGroup.userData.pickId = 'altar';

    const obsidianMat = new THREE.MeshStandardMaterial({ color: 0x2a2433, map: this.stoneTex, roughness: 0.65, metalness: 0.25 });
    const runeGoldMat = new THREE.MeshStandardMaterial({ color: 0xf59e0b, emissive: 0xd97706, emissiveIntensity: 0.55, roughness: 0.25, metalness: 0.9 });

    const plinth = new THREE.Mesh(new THREE.BoxGeometry(2.1, 0.24, 1.25), obsidianMat);
    plinth.position.y = 0.12;
    const body = new THREE.Mesh(new THREE.BoxGeometry(1.75, 0.82, 0.96), obsidianMat);
    body.position.y = 0.65;
    const slab = new THREE.Mesh(new THREE.BoxGeometry(2.05, 0.16, 1.18), obsidianMat);
    slab.position.y = 1.12;
    const trim = new THREE.Mesh(new THREE.BoxGeometry(2.09, 0.045, 1.22), runeGoldMat);
    trim.position.y = 1.18;
    this.altarGroup.add(plinth, body, slab, trim);

    // Physical swords container on altar slab
    this.altarSwordsContainer = new THREE.Group();
    this.altarSwordsContainer.position.y = 1.26;
    this.altarGroup.add(this.altarSwordsContainer);
    this.altarSwordKey = '';

    this.scene.add(this.altarGroup);
    this.pickables.push(this.altarGroup);

    // 3D Brass Tribute Bell right beside altar
    this.bellGroup = new THREE.Group();
    this.bellGroup.position.set(5.68, 0, -1.72);
    this.bellGroup.userData.pickId = 'bell';

    const ironMat = new THREE.MeshStandardMaterial({ color: 0x2d2d35, roughness: 0.42, metalness: 0.85 });
    const brassMat = new THREE.MeshStandardMaterial({
      color: 0xfbbf24,
      emissive: 0xb45309,
      emissiveIntensity: 0.28,
      roughness: 0.22,
      metalness: 0.95
    });

    const post = new THREE.Mesh(new THREE.CylinderGeometry(0.055, 0.07, 2.25, 8), ironMat);
    post.position.set(0.28, 1.12, 0);
    const arm = new THREE.Mesh(new THREE.BoxGeometry(0.55, 0.07, 0.07), ironMat);
    arm.position.set(0.05, 2.22, 0);
    this.bellGroup.add(post, arm);

    this.bellPivot = new THREE.Group();
    this.bellPivot.position.set(-0.14, 2.18, 0);
    const bellCrown = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.14, 0.14, 14), brassMat);
    bellCrown.position.y = -0.10;
    const bellBody = new THREE.Mesh(new THREE.CylinderGeometry(0.14, 0.27, 0.36, 16, 1, true), brassMat);
    bellBody.material.side = THREE.DoubleSide;
    bellBody.position.y = -0.34;
    const bellRim = new THREE.Mesh(new THREE.TorusGeometry(0.27, 0.032, 8, 18), brassMat);
    bellRim.rotation.x = Math.PI / 2;
    bellRim.position.y = -0.52;
    const clapper = new THREE.Mesh(new THREE.SphereGeometry(0.065, 10, 10), brassMat);
    clapper.position.y = -0.54;
    this.bellPivot.add(bellCrown, bellBody, bellRim, clapper);
    this.bellGroup.add(this.bellPivot);

    const bellHit = new THREE.Mesh(new THREE.BoxGeometry(0.85, 1.2, 0.85), new THREE.MeshBasicMaterial({ visible: false }));
    bellHit.position.set(-0.08, 1.78, 0);
    this.bellGroup.add(bellHit);

    this.scene.add(this.bellGroup);
    this.pickables.push(this.bellGroup);

    // Iron Bars Archway behind altar at z = -4.25
    this.ironBarsGroup = new THREE.Group();
    this.ironBarsGroup.position.set(4.8, 0, -4.25);
    const archMat = new THREE.MeshStandardMaterial({ color: 0x26212c, map: this.stoneTex, roughness: 0.9 });
    const archTop = new THREE.Mesh(new THREE.BoxGeometry(3.6, 0.6, 0.5), archMat);
    archTop.position.y = 4.1;
    this.ironBarsGroup.add(archTop);

    for (let i = -3; i <= 3; i++) {
      const bar = new THREE.Mesh(new THREE.CylinderGeometry(0.05, 0.05, 4.1, 8), ironMat);
      bar.position.set(i * 0.44, 2.05, 0);
      this.ironBarsGroup.add(bar);
    }
    const crossBar = new THREE.Mesh(new THREE.BoxGeometry(3.1, 0.09, 0.1), ironMat);
    crossBar.position.set(0, 2.05, 0);
    this.ironBarsGroup.add(crossBar);
    this.scene.add(this.ironBarsGroup);

    // Dark cavern recess + Procedural 3D Dragon Head & Glowing Slit Eyes behind bars
    this.dragonGroup = new THREE.Group();
    this.dragonGroup.position.set(4.8, 2.25, -5.85);
    this.dragonGroup.userData.pickId = 'dragon_boss';

    // Cavern dark backdrop
    const cavernBack = new THREE.Mesh(
      new THREE.PlaneGeometry(8, 7),
      new THREE.MeshBasicMaterial({ color: 0x0b070c })
    );
    cavernBack.position.set(0, 0.4, -1.8);
    this.dragonGroup.add(cavernBack);

    const scaleMat = new THREE.MeshStandardMaterial({ color: 0x1a0c14, roughness: 0.48, metalness: 0.58 });
    const hornMat = new THREE.MeshStandardMaterial({ color: 0x92400e, roughness: 0.35, metalness: 0.7 });
    this.dragonEyeMat = new THREE.MeshStandardMaterial({
      color: 0xffaa00,
      emissive: 0xff5500,
      emissiveIntensity: 2.2,
      roughness: 0.1
    });
    const pupilMat = new THREE.MeshBasicMaterial({ color: 0x090406 });
    const jawGlowMat = new THREE.MeshBasicMaterial({ color: 0xff4500 });

    // Sculpted Dragon Skull / Snout
    this.dragonHead = new THREE.Group();
    const cranium = new THREE.Mesh(new THREE.BoxGeometry(1.45, 0.95, 1.3), scaleMat);
    cranium.position.set(0, 0.18, 0);
    const snout = new THREE.Mesh(new THREE.BoxGeometry(0.92, 0.56, 1.05), scaleMat);
    snout.position.set(0, -0.05, 0.95);
    this.dragonHead.add(cranium, snout);

    // Lower jaw (animates on roar/attack)
    this.dragonJaw = new THREE.Group();
    this.dragonJaw.position.set(0, -0.35, 0.35);
    const jawMesh = new THREE.Mesh(new THREE.BoxGeometry(0.82, 0.28, 1.05), scaleMat);
    jawMesh.position.set(0, -0.08, 0.52);
    const mouthFire = new THREE.Mesh(new THREE.BoxGeometry(0.62, 0.14, 0.72), jawGlowMat);
    mouthFire.position.set(0, 0.05, 0.48);
    this.dragonJaw.add(jawMesh, mouthFire);
    this.dragonHead.add(this.dragonJaw);

    // Sweeping Horns
    for (let side of [-1, 1]) {
      const horn1 = new THREE.Mesh(new THREE.ConeGeometry(0.16, 1.25, 7), hornMat);
      horn1.position.set(side * 0.72, 0.88, -0.25);
      horn1.rotation.z = -side * 0.48;
      horn1.rotation.x = -0.38;
      this.dragonHead.add(horn1);

      const horn2 = new THREE.Mesh(new THREE.ConeGeometry(0.1, 0.72, 6), hornMat);
      horn2.position.set(side * 0.86, 0.32, -0.05);
      horn2.rotation.z = -side * 0.82;
      this.dragonHead.add(horn2);

      // Prominent Glowing Dragon Eyes + Vertical Slit Pupils
      const eyeGroup = new THREE.Group();
      eyeGroup.position.set(side * 0.48, 0.32, 0.72);
      const eyeOrb = new THREE.Mesh(new THREE.SphereGeometry(0.18, 12, 12), this.dragonEyeMat);
      eyeOrb.scale.set(1.25, 0.78, 0.65);
      const pupil = new THREE.Mesh(new THREE.BoxGeometry(0.055, 0.24, 0.14), pupilMat);
      pupil.position.z = 0.08;
      const brow = new THREE.Mesh(new THREE.BoxGeometry(0.46, 0.1, 0.2), scaleMat);
      brow.position.set(0, 0.16, 0.04);
      brow.rotation.z = -side * 0.24;
      eyeGroup.add(eyeOrb, pupil, brow);
      this.dragonHead.add(eyeGroup);
    }

    // Dragon hit flash overlay material reference
    this.dragonScaleMat = scaleMat;
    const dragonHitBox = new THREE.Mesh(new THREE.BoxGeometry(2.6, 2.4, 2.2), new THREE.MeshBasicMaterial({ visible: false }));
    this.dragonHead.add(dragonHitBox);

    this.dragonGroup.add(this.dragonHead);
    this.scene.add(this.dragonGroup);
    this.pickables.push(this.dragonGroup);
  }

  // Distinct procedural 3D sculpture per relic ID
  _createRelicSculpture(relicId, scale) {
    const THREE = this.THREE;
    const g = new THREE.Group();
    const sc = scale || 1.0;
    const relic = DATA.RELIC_MAP[relicId];
    const rarityColor = relic && relic.rarity === 'legendary' ? 0xfbbf24
      : (relic && relic.rarity === 'rare' ? 0xa855f7 : 0x38bdf8);

    const metalMat = new THREE.MeshStandardMaterial({ color: 0xd1d5db, emissive: rarityColor, emissiveIntensity: 0.35, roughness: 0.26, metalness: 0.9 });
    const accentMat = new THREE.MeshStandardMaterial({ color: rarityColor, emissive: rarityColor, emissiveIntensity: 0.7, roughness: 0.2, metalness: 0.6 });

    if (relicId === 'cracked_joint' || relicId === 'steady_anvil' || relicId === 'unyielding_stone') {
      const plate = new THREE.Mesh(new THREE.BoxGeometry(0.24, 0.28, 0.07), metalMat);
      const seam = new THREE.Mesh(new THREE.BoxGeometry(0.03, 0.29, 0.08), accentMat);
      seam.rotation.z = 0.35;
      g.add(plate, seam);
    } else if (relicId === 'giant_spine') {
      for (let i = -1; i <= 1; i++) {
        const bone = new THREE.Mesh(new THREE.CylinderGeometry(0.07, 0.07, 0.08, 8), metalMat);
        bone.position.y = i * 0.1;
        const rib = new THREE.Mesh(new THREE.BoxGeometry(0.22, 0.03, 0.05), accentMat);
        rib.position.y = i * 0.1;
        g.add(bone, rib);
      }
    } else if (relicId === 'split_crown') {
      const band = new THREE.Mesh(new THREE.TorusGeometry(0.11, 0.025, 8, 16), accentMat);
      band.rotation.x = Math.PI / 2;
      g.add(band);
      for (let i = 0; i < 5; i++) {
        const a = (i / 5) * Math.PI * 2;
        const spike = new THREE.Mesh(new THREE.ConeGeometry(0.035, 0.12, 5), accentMat);
        spike.position.set(Math.cos(a) * 0.1, 0.07, Math.sin(a) * 0.1);
        g.add(spike);
      }
    } else if (relicId === 'undertaker_chalice') {
      const cup = new THREE.Mesh(new THREE.CylinderGeometry(0.11, 0.05, 0.16, 12), accentMat);
      cup.position.y = 0.08;
      const stem = new THREE.Mesh(new THREE.CylinderGeometry(0.025, 0.025, 0.12, 8), metalMat);
      stem.position.y = -0.05;
      const base = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.09, 0.03, 12), metalMat);
      base.position.y = -0.12;
      g.add(cup, stem, base);
    } else if (relicId === 'broken_excalibur' || relicId === 'gilded_hilt') {
      const sw = this._createSwordMesh(15, 0.30);
      sw.rotation.z = Math.PI / 3;
      g.add(sw);
    } else if (relicId === 'focus_censer') {
      const top = new THREE.Mesh(new THREE.ConeGeometry(0.1, 0.14, 10), accentMat);
      top.rotation.x = Math.PI;
      top.position.y = 0.07;
      const bot = new THREE.Mesh(new THREE.ConeGeometry(0.1, 0.14, 10), accentMat);
      bot.position.y = -0.07;
      g.add(top, bot);
    } else if (relicId === 'twin_seal' || relicId === 'royal_seal') {
      const r1 = new THREE.Mesh(new THREE.TorusGeometry(0.09, 0.022, 8, 16), accentMat);
      r1.position.x = -0.05;
      const r2 = new THREE.Mesh(new THREE.TorusGeometry(0.09, 0.022, 8, 16), metalMat);
      r2.position.x = 0.05;
      r2.rotation.y = Math.PI / 3;
      g.add(r1, r2);
    } else if (relicId === 'greed_scale') {
      const post = new THREE.Mesh(new THREE.CylinderGeometry(0.02, 0.03, 0.26, 8), metalMat);
      const beam = new THREE.Mesh(new THREE.BoxGeometry(0.28, 0.025, 0.025), accentMat);
      beam.position.y = 0.1;
      const pan1 = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.04, 0.03, 8), accentMat);
      pan1.position.set(-0.12, 0.02, 0);
      const pan2 = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.04, 0.03, 8), accentMat);
      pan2.position.set(0.12, 0.02, 0);
      g.add(post, beam, pan1, pan2);
    } else {
      // Crystal / Orb / Bell / Pendant
      const core = new THREE.Mesh(new THREE.OctahedronGeometry(0.13, 0), accentMat);
      const halo = new THREE.Mesh(new THREE.TorusGeometry(0.16, 0.015, 6, 16), metalMat);
      halo.rotation.x = Math.PI / 3;
      g.add(core, halo);
    }

    g.scale.setScalar(sc);
    return g;
  }

  _buildRelicStation() {
    const THREE = this.THREE;
    this.relicStationGroup = new THREE.Group();
    this.relicStationGroup.position.set(-5.2, 0, 2.8);
    this.relicStationGroup.rotation.y = Math.PI / 2; // faces +X

    const walnutMat = new THREE.MeshStandardMaterial({ color: 0x3b2416, map: this.woodTex, roughness: 0.72, metalness: 0.12 });
    const brassMat = new THREE.MeshStandardMaterial({ color: 0xd99b26, roughness: 0.28, metalness: 0.92 });
    const glassMat = new THREE.MeshStandardMaterial({
      color: 0xbae6fd,
      transparent: true,
      opacity: 0.18,
      roughness: 0.08,
      metalness: 0.2
    });
    const slotGlowMat = new THREE.MeshBasicMaterial({ color: 0xfde047 });

    // Main Steampunk Vending Machine Cabinet
    const lowerCabinet = new THREE.Mesh(new THREE.BoxGeometry(2.05, 1.05, 0.85), walnutMat);
    lowerCabinet.position.y = 0.525;
    const brassTrim = new THREE.Mesh(new THREE.BoxGeometry(2.12, 0.08, 0.90), brassMat);
    brassTrim.position.y = 1.06;
    const midBack = new THREE.Mesh(new THREE.BoxGeometry(2.05, 0.95, 0.22), walnutMat);
    midBack.position.set(0, 1.54, -0.32);
    const roof = new THREE.Mesh(new THREE.BoxGeometry(2.14, 0.12, 0.92), brassMat);
    roof.position.set(0, 2.04, 0);
    this.relicStationGroup.add(lowerCabinet, brassTrim, midBack, roof);

    // Glowing Sword-Coin Slot on front lower cabinet
    const coinFrame = new THREE.Mesh(new THREE.BoxGeometry(0.42, 0.22, 0.08), brassMat);
    coinFrame.position.set(0, 0.72, 0.44);
    const coinSlit = new THREE.Mesh(new THREE.BoxGeometry(0.28, 0.04, 0.10), slotGlowMat);
    coinSlit.position.set(0, 0.72, 0.45);
    this.relicStationGroup.add(coinFrame, coinSlit);

    // 3 Glass Display Chambers (interactive via Raycaster)
    this.vendingSlots = [];
    for (let i = 0; i < 3; i++) {
      const slotGroup = new THREE.Group();
      slotGroup.position.set((i - 1) * 0.64, 1.54, 0.05);
      slotGroup.userData.pickId = 'relic_slot_' + i;

      const pedestal = new THREE.Mesh(new THREE.CylinderGeometry(0.21, 0.24, 0.12, 12), brassMat);
      pedestal.position.y = -0.38;
      const glass = new THREE.Mesh(new THREE.BoxGeometry(0.54, 0.84, 0.56), glassMat);
      const itemHolder = new THREE.Group();
      itemHolder.position.y = -0.02;

      slotGroup.add(pedestal, glass, itemHolder);
      this.relicStationGroup.add(slotGroup);
      this.pickables.push(slotGroup);
      this.vendingSlots.push({ group: slotGroup, holder: itemHolder, relicId: null, bought: false });
    }

    // 8-Slot Physical 3D Wooden Relic Rack mounted above the vending machine
    const rackFrame = new THREE.Mesh(new THREE.BoxGeometry(2.14, 0.88, 0.36), walnutMat);
    rackFrame.position.set(0, 2.58, -0.18);
    const rackTop = new THREE.Mesh(new THREE.BoxGeometry(2.22, 0.07, 0.42), brassMat);
    rackTop.position.set(0, 3.04, -0.18);
    const rackMid = new THREE.Mesh(new THREE.BoxGeometry(2.14, 0.05, 0.38), brassMat);
    rackMid.position.set(0, 2.58, -0.16);
    this.relicStationGroup.add(rackFrame, rackTop, rackMid);

    this.rackSlots = [];
    for (let i = 0; i < 8; i++) {
      const row = Math.floor(i / 4); // 0 = top, 1 = bottom
      const col = i % 4;
      const holder = new THREE.Group();
      holder.position.set((col - 1.5) * 0.50, row === 0 ? 2.80 : 2.34, 0.02);
      const miniPad = new THREE.Mesh(new THREE.CylinderGeometry(0.14, 0.16, 0.04, 10), brassMat);
      miniPad.position.y = -0.14;
      holder.add(miniPad);
      const modelGroup = new THREE.Group();
      holder.add(modelGroup);
      this.relicStationGroup.add(holder);
      this.rackSlots.push({ holder: modelGroup, relicId: null });
    }

    this.scene.add(this.relicStationGroup);
  }

  _buildBossFirstPersonSword() {
    const THREE = this.THREE;
    // Parented to camera for crisp first-person slashing during Day 24 Dragon Boss!
    this.fpSwordGroup = new THREE.Group();
    this.fpSword = this._createSwordMesh(20, 0.85);
    this.fpSword.rotation.set(0.25, -Math.PI * 0.42, Math.PI * 0.32);
    this.fpSwordGroup.add(this.fpSword);
    this.fpSwordGroup.position.set(0.42, -0.46, -1.15);
    this.fpSwordGroup.visible = false;
    this.camera.add(this.fpSwordGroup);
    this.scene.add(this.camera);

    // Glowing slash arc crescent mesh
    const slashGeo = new THREE.RingGeometry(0.55, 0.88, 24, 1, -Math.PI * 0.4, Math.PI * 0.8);
    this.slashArcMat = new THREE.MeshBasicMaterial({
      color: 0xfde047,
      transparent: true,
      opacity: 0,
      side: THREE.DoubleSide
    });
    this.slashArc = new THREE.Mesh(slashGeo, this.slashArcMat);
    this.slashArc.position.set(0, 0.05, -1.35);
    this.slashArc.visible = false;
    this.camera.add(this.slashArc);
  }

  _initParticles() {
    const THREE = this.THREE;
    // Ambient floating embers around furnace & workshop
    const emberGeo = new THREE.BoxGeometry(0.035, 0.035, 0.035);
    const emberMat = new THREE.MeshBasicMaterial({ color: 0xff9e00 });
    for (let i = 0; i < 32; i++) {
      const m = new THREE.Mesh(emberGeo, emberMat);
      this._resetEmber(m, i < 16);
      this.scene.add(m);
      this.embers.push({ mesh: m, vy: 0.35 + Math.random() * 0.55, phase: Math.random() * 6.28, isFurnace: i < 16 });
    }
  }

  _resetEmber(mesh, isFurnace) {
    if (isFurnace) {
      mesh.position.set(-4.8 + (Math.random() - 0.5) * 1.4, 1.3 + Math.random() * 1.2, -1.0 + (Math.random() - 0.5) * 1.4);
    } else {
      mesh.position.set((Math.random() - 0.5) * 3.2, 0.8 + Math.random() * 2.2, (Math.random() - 0.5) * 2.6);
    }
  }

  _initHudCompositor() {
    const THREE = this.THREE;
    this.hudScene = new THREE.Scene();
    this.hudCamera = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 1);
    this.hudTexture = null;
    this.hudQuad = null;
  }

  attachHudCanvas(hudCanvas) {
    const THREE = this.THREE;
    this.hudTexture = new THREE.CanvasTexture(hudCanvas);
    this.hudTexture.minFilter = THREE.LinearFilter;
    this.hudTexture.magFilter = THREE.LinearFilter;
    this.hudTexture.generateMipmaps = false;
    this.hudTexture.encoding = THREE.sRGBEncoding;

    const mat = new THREE.MeshBasicMaterial({
      map: this.hudTexture,
      transparent: true,
      depthTest: false,
      depthWrite: false
    });
    const geo = new THREE.PlaneGeometry(2, 2);
    this.hudQuad = new THREE.Mesh(geo, mat);
    this.hudScene.add(this.hudQuad);
  }

  markHudDirty() {
    if (this.hudTexture) this.hudTexture.needsUpdate = true;
  }

  setStation(station) {
    if (this.stations[station]) {
      this.currentStation = station;
    }
  }

  pickAt(ndcX, ndcY) {
    this.raycaster.setFromCamera({ x: ndcX, y: ndcY }, this.camera);
    const hits = this.raycaster.intersectObjects(this.pickables, true);
    for (let i = 0; i < hits.length; i++) {
      let obj = hits[i].object;
      while (obj) {
        if (obj.userData && obj.userData.pickId) {
          return obj.userData.pickId;
        }
        obj = obj.parent;
      }
    }
    return null;
  }

  // Triggered by main.js on forge strike
  triggerHammerStrike(outcome, isFrenzy) {
    this.hammerPhase = 0.001;
    this.hammerSpeed = isFrenzy ? 2.6 : 1.15;
    this.impactFlash = outcome === 'great' ? 1.6 : (outcome === 'shatter' ? 1.4 : 1.0);

    const sparkColor = outcome === 'great' ? 0xfde047
      : (outcome === 'shatter' ? 0xef4444 : (outcome === 'damage' ? 0xf97316 : 0xffb703));
    const count = outcome === 'great' ? 32 : (isFrenzy ? 22 : 16);
    this.spawnSparks3D(0.0, 1.72, 0.02, count, sparkColor);
    this.spawnShockwave3D(0.0, 1.65, 0.02, sparkColor);

    this.localShake = isFrenzy ? 0.10 : 0.16;
    this.localShakeMag = outcome === 'great' ? 0.09 : (outcome === 'shatter' ? 0.14 : 0.055);

    if (outcome === 'shatter' || outcome === 'shatter_pending') {
      this.triggerShatterExplosion();
    }
  }

  triggerShatterExplosion() {
    const THREE = this.THREE;
    const sw = this.engine.getSelectedSword();
    const pal = getSwordPalette(sw ? sw.level : 5);
    const shardMat = new THREE.MeshStandardMaterial({
      color: pal.blade,
      emissive: 0xff4500,
      emissiveIntensity: 1.2,
      roughness: 0.25,
      metalness: 0.9
    });
    for (let i = 0; i < 18; i++) {
      const geo = new THREE.TetrahedronGeometry(0.07 + Math.random() * 0.07, 0);
      const mesh = new THREE.Mesh(geo, shardMat);
      mesh.position.set(-0.3 + Math.random() * 0.8, 1.72, (Math.random() - 0.5) * 0.15);
      this.scene.add(mesh);
      this.shards.push({
        mesh,
        vx: (Math.random() - 0.5) * 3.8,
        vy: 1.8 + Math.random() * 2.8,
        vz: (Math.random() - 0.5) * 3.2,
        rx: (Math.random() - 0.5) * 14,
        ry: (Math.random() - 0.5) * 14,
        life: 1.4
      });
    }
  }

  triggerPreheat() {
    this.preheatAnim = 1.6;
    this.spawnSparks3D(-4.5, 1.5, -0.8, 20, 0xff6a00);
  }

  triggerBellRing(failed) {
    this.bellVel = 8.5;
    this.spawnShockwave3D(5.82, 1.72, -1.75, 0xfde047);
    if (failed) {
      this.triggerDragonRoar();
    }
  }

  triggerDragonRoar() {
    this.dragonRoarAnim = 1.4;
    this.localShake = 0.45;
    this.localShakeMag = 0.14;
  }

  triggerBossSlash(isUltimate) {
    this.bossSlashPhase = 0.001;
    this.bossUltimateSlash = !!isUltimate;
    this.spawnSparks3D(4.8, 2.25, -4.8, isUltimate ? 38 : 18, isUltimate ? 0xfde047 : 0xfb7185);
    this.localShake = isUltimate ? 0.30 : 0.12;
    this.localShakeMag = isUltimate ? 0.12 : 0.06;
  }

  spawnSparks3D(x, y, z, count, colorHex) {
    const THREE = this.THREE;
    const mat = new THREE.MeshBasicMaterial({ color: colorHex || 0xffb703 });
    const geo = new THREE.BoxGeometry(0.024, 0.024, 0.11);
    for (let i = 0; i < count; i++) {
      const m = new THREE.Mesh(geo, mat);
      m.position.set(x, y, z);
      this.scene.add(m);
      const a = Math.random() * Math.PI * 2;
      const spd = 1.4 + Math.random() * 3.4;
      this.sparks.push({
        mesh: m,
        vx: Math.cos(a) * spd,
        vy: 1.4 + Math.random() * 3.2,
        vz: Math.sin(a) * spd,
        life: 0.45 + Math.random() * 0.45
      });
    }
  }

  spawnShockwave3D(x, y, z, colorHex) {
    const THREE = this.THREE;
    const mat = new THREE.MeshBasicMaterial({
      color: colorHex || 0xfde047,
      transparent: true,
      opacity: 0.85,
      side: THREE.DoubleSide
    });
    const m = new THREE.Mesh(new THREE.RingGeometry(0.08, 0.15, 20), mat);
    m.rotation.x = -Math.PI / 2;
    m.position.set(x, y, z);
    this.scene.add(m);
    this.shockwaves.push({ mesh: m, mat, life: 0.35, maxLife: 0.35 });
  }

  _syncDynamicObjects() {
    const st = this.engine.state;
    const sel = this.engine.getSelectedSword();
    const isFrenzy = !!(sel && this.engine.isFrenzyActiveOn(sel));

    // 1. Sync Anvil Sword
    this.anvilSword.visible = !!sel && !st.pendingShatter;
    if (sel) {
      this._updateSwordAppearance(this.anvilSword, sel, isFrenzy);
    }

    // 2. Sync Furnace Sword
    const showFurnaceSword = this.currentStation === 'furnace' && !!sel && (sel.preheatLeft > 0 || this.preheatAnim > 0 || sel.strikes === 0);
    this.furnaceSword.visible = showFurnaceSword;
    if (showFurnaceSword) {
      this._updateSwordAppearance(this.furnaceSword, sel, false);
      const slideIn = (sel.preheatLeft > 0 || this.preheatAnim > 0) ? 0.18 : 0.78;
      this.furnaceSword.position.z += (slideIn - this.furnaceSword.position.z) * 0.12;
    }

    // 3. Sync Physical Swords on 3D Tribute Altar
    const altarSwords = st.swords.filter((s) => s.onAltar);
    const key = altarSwords.map((s) => s.id + ':' + s.level).join('|');
    if (key !== this.altarSwordKey) {
      this.altarSwordKey = key;
      while (this.altarSwordsContainer.children.length > 0) {
        this.altarSwordsContainer.remove(this.altarSwordsContainer.children[0]);
      }
      const n = Math.min(altarSwords.length, 6);
      for (let i = 0; i < n; i++) {
        const sw = altarSwords[i];
        const m = this._createSwordMesh(sw.level, 0.76);
        m.rotation.y = Math.PI / 2;
        const spread = n === 1 ? 0 : (i / (n - 1) - 0.5) * Math.min(1.45, n * 0.34);
        m.position.set(spread, 0.04, 0.06);
        this._updateSwordAppearance(m, sw, false);
        this.altarSwordsContainer.add(m);
      }
    }

    // 4. Sync 3D Relic Vending Machine Chambers
    for (let i = 0; i < 3; i++) {
      const slot = this.vendingSlots[i];
      const shopItem = st.shopRelics[i];
      const wantId = shopItem ? shopItem.id : null;
      const bought = !!(shopItem && shopItem.bought);
      if (slot.relicId !== wantId || slot.bought !== bought) {
        slot.relicId = wantId;
        slot.bought = bought;
        while (slot.holder.children.length > 0) {
          slot.holder.remove(slot.holder.children[0]);
        }
        if (wantId && !bought) {
          slot.holder.add(this._createRelicSculpture(wantId, 1.05));
        }
      }
    }

    // 5. Sync 8-Slot 3D Relic Rack
    for (let i = 0; i < 8; i++) {
      const rslot = this.rackSlots[i];
      const rid = st.relics[i] || null;
      if (rslot.relicId !== rid) {
        rslot.relicId = rid;
        while (rslot.holder.children.length > 0) {
          rslot.holder.remove(rslot.holder.children[0]);
        }
        if (rid) {
          rslot.holder.add(this._createRelicSculpture(rid, 0.68));
        }
      }
    }

    // 6. Sync Iron Bars & Dragon Boss First-Person Sword
    const inBoss = !!(st.boss && st.boss.active);
    this.ironBarsGroup.visible = !inBoss;
    this.fpSwordGroup.visible = inBoss;
    if (inBoss) {
      const bsw = this.engine.getBossSword();
      if (bsw) this._updateSwordAppearance(this.fpSword, bsw, bsw.level >= 30);
    }
  }

  update(dt) {
    this.time += dt;
    const st = this.engine.state;
    const sel = this.engine.getSelectedSword();
    const isFrenzy = !!(sel && this.engine.isFrenzyActiveOn(sel));
    const inBoss = !!(st.boss && st.boss.active);

    if (inBoss && this.currentStation !== 'boss') {
      this.currentStation = 'boss';
      this.camPos.copy(this.stations.boss.pos);
      this.camLook.copy(this.stations.boss.look);
    } else if (!inBoss && this.currentStation === 'boss') {
      this.currentStation = 'forge';
    }

    this._syncDynamicObjects();

    // Smoothly dampened camera pan & lookAt
    const target = this.stations[this.currentStation] || this.stations.forge;
    const lerpRate = Math.min(1, dt * 9.5);
    this.camPos.lerp(target.pos, lerpRate);
    this.camLook.lerp(target.look, lerpRate);

    // Subtle Frenzy zoom-in FOV
    const wantFov = (isFrenzy && this.currentStation === 'forge') ? 42 : this.baseFov;
    if (Math.abs(this.camera.fov - wantFov) > 0.05) {
      this.camera.fov += (wantFov - this.camera.fov) * Math.min(1, dt * 8);
      this.camera.updateProjectionMatrix();
    }

    // Apply micro-shake
    let sx = 0;
    let sy = 0;
    if (this.localShake > 0) {
      this.localShake = Math.max(0, this.localShake - dt);
      sx = (Math.random() - 0.5) * this.localShakeMag;
      sy = (Math.random() - 0.5) * this.localShakeMag;
    }
    this.camera.position.set(this.camPos.x + sx, this.camPos.y + sy, this.camPos.z);
    this.camera.lookAt(this.camLook.x, this.camLook.y, this.camLook.z);

    // Animate 3D Hammer (wind-up -> slam -> recoil)
    if (this.hammerPhase > 0) {
      this.hammerPhase += dt * 4.4 * this.hammerSpeed;
      if (this.hammerPhase >= 1.0) {
        this.hammerPhase = 0;
        this.hammerPivot.rotation.z = this.hammerBaseRotZ;
        this.hammerPivot.position.y = 2.38;
      } else {
        let angle = this.hammerBaseRotZ;
        let py = 2.38;
        if (this.hammerPhase < 0.25) {
          // Wind-up
          const t = this.hammerPhase / 0.25;
          angle = this.hammerBaseRotZ - t * 0.55;
          py = 2.38 + t * 0.16;
        } else if (this.hammerPhase < 0.45) {
          // Fast slam onto sword
          const t = (this.hammerPhase - 0.25) / 0.20;
          angle = (this.hammerBaseRotZ - 0.55) + t * 1.32;
          py = 2.54 - t * 0.52;
        } else {
          // Recoil back to rest
          const t = (this.hammerPhase - 0.45) / 0.55;
          angle = (this.hammerBaseRotZ + 0.77) * (1 - t) + this.hammerBaseRotZ * t;
          py = 2.02 + t * 0.36;
        }
        this.hammerPivot.rotation.z = angle;
        this.hammerPivot.position.y = py;
      }
    } else {
      // Gentle idle hover
      this.hammerPivot.position.y = 2.38 + Math.sin(this.time * 2.4) * 0.035;
      this.hammerPivot.rotation.z = this.hammerBaseRotZ + Math.sin(this.time * 1.8) * 0.03;
    }

    // Dynamic forge & anvil lighting
    if (this.impactFlash > 0) this.impactFlash = Math.max(0, this.impactFlash - dt * 6.5);
    if (isFrenzy) {
      this.anvilLight.color.setHex(0xffe066);
      this.anvilLight.intensity = 4.2 + Math.sin(this.time * 20) * 0.6 + this.impactFlash * 3.0;
    } else {
      this.anvilLight.color.setHex(0xffaa44);
      this.anvilLight.intensity = 2.2 + Math.sin(this.time * 5.2) * 0.2 + this.impactFlash * 3.2;
    }

    // Furnace fire breathing
    const fireFlicker = 0.85 + Math.sin(this.time * 9.5) * 0.14 + Math.cos(this.time * 15.3) * 0.08;
    this.furnaceLight.intensity = (this.preheatAnim > 0 ? 5.2 : 3.8) * fireFlicker;
    this.coalMat.emissiveIntensity = (this.preheatAnim > 0 ? 2.1 : 1.35) * fireFlicker;
    if (this.preheatAnim > 0) this.preheatAnim = Math.max(0, this.preheatAnim - dt);

    for (let i = 0; i < this.furnaceFlames.length; i++) {
      const f = this.furnaceFlames[i];
      const syf = 0.82 + Math.sin(this.time * 11 + f.phase) * 0.24;
      f.outer.scale.set(1, syf, 1);
      f.inner.scale.set(1, 0.88 + Math.cos(this.time * 14 + f.phase) * 0.2, 1);
    }
    for (let i = 0; i < this.wallFlames.length; i++) {
      this.wallFlames[i].scale.y = 0.85 + Math.sin(this.time * 12 + i * 2) * 0.22;
    }

    // Brass Tribute Bell pendulum physics
    const bellAccel = -26.0 * this.bellSwing - 3.2 * this.bellVel;
    this.bellVel += bellAccel * dt;
    this.bellSwing += this.bellVel * dt;
    this.bellPivot.rotation.z = this.bellSwing;

    // Dragon breathing, Rage eye color & Boss hit flash
    const rage = st.dragonRage || 0;
    const roaring = this.dragonRoarAnim > 0;
    if (this.dragonRoarAnim > 0) this.dragonRoarAnim = Math.max(0, this.dragonRoarAnim - dt);

    const eyeHex = (rage >= 2 || roaring || inBoss) ? 0xff1e00 : (rage === 1 ? 0xff5500 : 0xffaa00);
    this.dragonEyeMat.emissive.setHex(eyeHex);
    this.dragonEyeMat.color.setHex(eyeHex);
    this.dragonEyeMat.emissiveIntensity = (roaring ? 3.8 : 2.1) + Math.sin(this.time * 3.5) * 0.45;
    this.dragonLight.color.setHex(eyeHex);
    this.dragonLight.intensity = (roaring ? 5.5 : 3.0) + Math.sin(this.time * 3.5) * 0.4;

    this.dragonHead.position.y = Math.sin(this.time * 2.1) * 0.08;
    this.dragonJaw.rotation.x = roaring ? 0.48 : (inBoss ? 0.16 + Math.sin(this.time * 4) * 0.08 : 0.04);
    if (this.engine.bossHitFlash > 0) {
      this.dragonScaleMat.emissive.setHex(0xef4444);
      this.dragonScaleMat.emissiveIntensity = this.engine.bossHitFlash * 0.65;
    } else {
      this.dragonScaleMat.emissive.setHex(0x000000);
      this.dragonScaleMat.emissiveIntensity = 0;
    }

    // First-person Boss Sword slash animation
    if (this.bossSlashPhase > 0) {
      this.bossSlashPhase += dt * 4.2;
      if (this.bossSlashPhase >= 1.0) {
        this.bossSlashPhase = 0;
        this.fpSwordGroup.position.set(0.42, -0.46, -1.15);
        this.fpSwordGroup.rotation.set(0, 0, 0);
        this.slashArc.visible = false;
      } else {
        const p = this.bossSlashPhase;
        const swing = Math.sin(p * Math.PI);
        this.fpSwordGroup.position.set(0.42 - swing * 0.95, -0.46 + swing * 0.48, -1.15 - swing * 0.18);
        this.fpSwordGroup.rotation.z = swing * 1.65;
        this.slashArc.visible = true;
        this.slashArcMat.color.setHex(this.bossUltimateSlash ? 0xfde047 : 0xfb7185);
        this.slashArcMat.opacity = Math.sin(p * Math.PI) * 0.9;
        this.slashArc.scale.setScalar(this.bossUltimateSlash ? 1.45 : 1.0);
        this.slashArc.rotation.z = -0.5 + p * 1.8;
      }
    } else if (inBoss) {
      this.fpSwordGroup.position.y = -0.46 + Math.sin(this.time * 3.2) * 0.025;
    }

    // Rotate 3D relics in vending machine & 8-slot rack
    for (let i = 0; i < this.vendingSlots.length; i++) {
      const h = this.vendingSlots[i].holder;
      h.rotation.y = this.time * 1.3 + i * 1.1;
      h.position.y = -0.02 + Math.sin(this.time * 2.4 + i) * 0.035;
    }
    for (let i = 0; i < this.rackSlots.length; i++) {
      this.rackSlots[i].holder.rotation.y = this.time * 1.1 + i * 0.7;
    }

    // Update ambient embers
    for (let i = 0; i < this.embers.length; i++) {
      const e = this.embers[i];
      e.mesh.position.y += e.vy * dt * (isFrenzy && !e.isFurnace ? 2.4 : 1.0);
      e.mesh.position.x += Math.sin(this.time * 3 + e.phase) * dt * 0.18;
      if (e.mesh.position.y > 3.6) this._resetEmber(e.mesh, e.isFurnace);
    }

    // Update 3D spark particles with gravity & anvil bounce
    for (let i = this.sparks.length - 1; i >= 0; i--) {
      const sp = this.sparks[i];
      sp.life -= dt;
      sp.vy -= 9.8 * dt;
      sp.mesh.position.x += sp.vx * dt;
      sp.mesh.position.y += sp.vy * dt;
      sp.mesh.position.z += sp.vz * dt;
      if (sp.mesh.position.y < 1.63 && Math.abs(sp.mesh.position.x) < 0.8 && Math.abs(sp.mesh.position.z) < 0.5 && sp.vy < 0) {
        sp.mesh.position.y = 1.63;
        sp.vy *= -0.45;
      }
      if (sp.life <= 0) {
        this.scene.remove(sp.mesh);
        this.sparks.splice(i, 1);
      }
    }

    // Update 3D shatter sword shards
    for (let i = this.shards.length - 1; i >= 0; i--) {
      const sh = this.shards[i];
      sh.life -= dt;
      sh.vy -= 9.2 * dt;
      sh.mesh.position.x += sh.vx * dt;
      sh.mesh.position.y += sh.vy * dt;
      sh.mesh.position.z += sh.vz * dt;
      sh.mesh.rotation.x += sh.rx * dt;
      sh.mesh.rotation.y += sh.ry * dt;
      if (sh.mesh.position.y < 0.08) {
        sh.mesh.position.y = 0.08;
        sh.vy *= -0.35;
        sh.vx *= 0.65;
        sh.vz *= 0.65;
      }
      if (sh.life <= 0) {
        this.scene.remove(sh.mesh);
        this.shards.splice(i, 1);
      }
    }

    // Update 3D shockwave rings
    for (let i = this.shockwaves.length - 1; i >= 0; i--) {
      const sw = this.shockwaves[i];
      sw.life -= dt;
      const t = 1 - sw.life / sw.maxLife;
      sw.mesh.scale.setScalar(1 + t * 5.2);
      sw.mat.opacity = Math.max(0, (1 - t) * 0.85);
      if (sw.life <= 0) {
        this.scene.remove(sw.mesh);
        this.shockwaves.splice(i, 1);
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
