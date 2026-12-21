import * as THREE from "./three.module.min.js";
const params = new URLSearchParams(location.search);
const form = params.get("sword") || "decent_iron_sword";
const renderer = new THREE.WebGLRenderer({antialias:true, preserveDrawingBuffer:true});
renderer.setSize(640,640); renderer.setPixelRatio(1);
document.body.appendChild(renderer.domElement);
const scene = new THREE.Scene(); scene.background = new THREE.Color(0x1a1a1e);
const camera = new THREE.PerspectiveCamera(35,1,0.05,50);
camera.position.set(1.15, 1.35, 1.55); camera.lookAt(0.15, 0.08, 0); // 3/4 top so silhouette width reads
scene.add(new THREE.AmbientLight(0xffffff, 0.55));
const L = new THREE.DirectionalLight(0xffffff, 1.1); L.position.set(2,3,2); scene.add(L);
const L2 = new THREE.DirectionalLight(0xffccaa, 0.5); L2.position.set(-2,1,1); scene.add(L2);
const COLORS = {
  blade:0xc8d2e0, steel:0xb0b8c4, iron:0x6b7078, dark_iron:0x2a2c32, rust:0x8c4824,
  silver:0xe0e6f0, wood:0x734c28, oak:0x9a7040, dark_wood:0x3a2414, grip:0x47301c,
  wrap_red:0x8c2018, brass:0xd9a844, gold:0xf2c238, stone:0x808084, coral:0xe03848,
  ivory:0xede3cc, teal:0x1f7a8c, cyan:0x40e6fa, green:0x388433, kelp:0x296629,
  pink:0xd96b8c, fish:0x6b8cad, orange:0xe07a1e, crystal:0x4dc7fa, navy:0x1a244f,
  banner_blue:0x2e52b8, roof_red:0xb82919, bone:0xe6dbc0, yellow:0xf2c726, ember:0xff4a0a, metal:0x52565e
};
function mat(name){
  const c = COLORS[name] ?? 0x888888;
  const woodish = name.includes("wood")||name==="oak"||name==="grip"||name==="wrap_red";
  const m = new THREE.MeshStandardMaterial({color:c, roughness:0.45, metalness: woodish?0.05:0.55});
  if(name==="cyan"||name==="crystal"||name==="ember"){ m.emissive=new THREE.Color(c); m.emissiveIntensity=0.5; }
  return m;
}
async function loadOBJ(url){
  const text = await (await fetch(url)).text();
  const vs=[[0,0,0]], vns=[[0,1,0]];
  const groups=new Map(); let cur="metal";
  const ensure=m=>{ if(!groups.has(m)) groups.set(m,{pos:[],nor:[]}); return groups.get(m); };
  for(const raw of text.split("
")){
    const line=raw.trim(); if(!line||line[0]==="#") continue;
    const p=line.split(/\s+/);
    if(p[0]==="v") vs.push([+p[1],+p[2],+p[3]]);
    else if(p[0]==="vn") vns.push([+p[1],+p[2],+p[3]]);
    else if(p[0]==="usemtl") cur=p[1];
    else if(p[0]==="f"){
      const g=ensure(cur);
      const idxs=p.slice(1).map(s=>s.split("/").map(Number));
      for(let i=1;i<idxs.length-1;i++){
        for(const id of [idxs[0],idxs[i],idxs[i+1]]){
          const v=vs[id[0]], n=vns[id[2]]||[0,1,0];
          g.pos.push(v[0],v[1],v[2]); g.nor.push(n[0],n[1],n[2]);
        }
      }
    }
  }
  const root=new THREE.Group();
  for(const [name,g] of groups){
    const geo=new THREE.BufferGeometry();
    geo.setAttribute("position", new THREE.Float32BufferAttribute(g.pos,3));
    geo.computeVertexNormals();
    root.add(new THREE.Mesh(geo, mat(name)));
  }
  return root;
}
const sword = await loadOBJ("/Models/Swords/"+form+".obj");
const box=new THREE.Box3().setFromObject(sword); const size=new THREE.Vector3(); box.getSize(size);
const center=new THREE.Vector3(); box.getCenter(center);
sword.position.sub(center);
const s = 1.6 / Math.max(size.x, size.y, size.z);
sword.scale.setScalar(s);
scene.add(sword);
sword.rotation.x = 0.55; // 3/4 top — broad face readable
const grid=new THREE.GridHelper(3,12,0x444444,0x333333); grid.position.y=-0.55; scene.add(grid);
renderer.render(scene,camera);
window.__RENDER_DONE=true;
