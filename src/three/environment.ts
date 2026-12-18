import * as THREE from 'three';
import { assets } from './assets';
import { glowTexture, lavaTexture } from './textures';

export interface Theme {
  /** sky gradient: zenith → horizon */
  skyTop: string; skyBottom: string;
  cloudColor: string; clouds: number;
  fog: string; fogNear: number; fogFar: number;
  sun: string; sunIntensity: number; sunDir: [number, number, number];
  hemiSky: string; hemiGround: string; ambient: number; envIntensity: number;
  exposure: number;
  ladder: 'wood' | 'stone' | 'basalt' | 'crystal';
  particles: { color: string; count: number; size: number; speed: number; rise: boolean; drift: number };
  tile: string; tileFound: string;
}

export const THEMES: Theme[] = [
  { skyTop: '#3f84d1', skyBottom: '#d9ebf7', cloudColor: '#ffffff', clouds: 0.45, fog: '#cfe2f1', fogNear: 45, fogFar: 260,
    sun: '#fff1dc', sunIntensity: 2.6, sunDir: [0.45, 0.55, 0.7], hemiSky: '#cfe6ff', hemiGround: '#90a4bb', ambient: 0.45, envIntensity: 0.7, exposure: 0.95,
    ladder: 'wood', particles: { color: '#ffffff', count: 700, size: 0.2, speed: 1.1, rise: false, drift: 0.6 }, tile: '#e3f1fa', tileFound: '#ffd447' },
  { skyTop: '#3d9be0', skyBottom: '#e4f4dc', cloudColor: '#ffffff', clouds: 0.55, fog: '#cfe5c9', fogNear: 40, fogFar: 230,
    sun: '#fff1c4', sunIntensity: 2.8, sunDir: [-0.4, 0.6, 0.65], hemiSky: '#d8f5ff', hemiGround: '#4d7a33', ambient: 0.45, envIntensity: 0.8, exposure: 1.0,
    ladder: 'wood', particles: { color: '#fff7a8', count: 160, size: 0.22, speed: 0.25, rise: true, drift: 1.2 }, tile: '#eef7e4', tileFound: '#ffd447' },
  { skyTop: '#3a86c8', skyBottom: '#f8e2bd', cloudColor: '#fff6ea', clouds: 0.15, fog: '#f0d9b3', fogNear: 40, fogFar: 250,
    sun: '#ffe1ac', sunIntensity: 3.0, sunDir: [0.55, 0.45, 0.55], hemiSky: '#ffe6c2', hemiGround: '#b98a4e', ambient: 0.4, envIntensity: 0.75, exposure: 0.95,
    ladder: 'stone', particles: { color: '#f7deb0', count: 260, size: 0.14, speed: 0.6, rise: false, drift: 2.2 }, tile: '#fbf0db', tileFound: '#ffcf3f' },
  { skyTop: '#1d0f1c', skyBottom: '#b5462a', cloudColor: '#4a2626', clouds: 0.7, fog: '#6e3226', fogNear: 55, fogFar: 280,
    sun: '#ffab70', sunIntensity: 2.2, sunDir: [-0.5, 0.35, 0.6], hemiSky: '#ff9b6b', hemiGround: '#2a1616', ambient: 0.45, envIntensity: 0.6, exposure: 1.05,
    ladder: 'basalt', particles: { color: '#ffae3d', count: 260, size: 0.18, speed: 0.9, rise: true, drift: 0.5 }, tile: '#f4e3d8', tileFound: '#ffb53f' },
  { skyTop: '#5a9cf0', skyBottom: '#ffe0ee', cloudColor: '#ffffff', clouds: 0.35, fog: '#efe6f6', fogNear: 50, fogFar: 300,
    sun: '#fff4e6', sunIntensity: 2.6, sunDir: [0.35, 0.6, 0.7], hemiSky: '#ffffff', hemiGround: '#b6a8e0', ambient: 0.5, envIntensity: 0.85, exposure: 1.0,
    ladder: 'crystal', particles: { color: '#ffffff', count: 220, size: 0.2, speed: 0.3, rise: true, drift: 0.9 }, tile: '#f3f0ff', tileFound: '#ffd447' },
];

// ---------------------------------------------------------------- noise
let seed = 1;
let s = 1;
const rnd = () => ((s = (s * 16807) % 2147483647) / 2147483647);
const range = (a: number, b: number) => a + rnd() * (b - a);
const smooth = (a: number, b: number, x: number) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
function hash(x: number, z: number) { const v = Math.sin(x * 127.1 + z * 311.7 + seed * 17.3) * 43758.5453; return v - Math.floor(v); }
function vnoise(x: number, z: number) {
  const xi = Math.floor(x), zi = Math.floor(z), xf = x - xi, zf = z - zi;
  const u = xf * xf * (3 - 2 * xf), v = zf * zf * (3 - 2 * zf);
  const a = hash(xi, zi), b = hash(xi + 1, zi), c = hash(xi, zi + 1), d = hash(xi + 1, zi + 1);
  return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
}
function fbm(x: number, z: number, oct = 5) { let sum = 0, amp = 0.5, f = 1; for (let i = 0; i < oct; i++) { sum += amp * vnoise(x * f, z * f); f *= 2.03; amp *= 0.5; } return sum / (1 - Math.pow(0.5, oct)); }
function ridged(x: number, z: number, oct = 5) { let sum = 0, amp = 0.5, f = 1, w = 1; for (let i = 0; i < oct; i++) { let n = 1 - Math.abs(vnoise(x * f, z * f) * 2 - 1); n *= n * w; w = Math.min(1, n * 1.6); sum += n * amp; f *= 2.1; amp *= 0.5; } return sum; }

/** Ground height for each world. The ladder stands on a flat clearing at the origin. */
function heightAt(world: number, x: number, z: number): number {
  const d = Math.hypot(x / 15, z > 0 ? z / 16 : z / 11);
  const open = smooth(0.85, 2.3, d);
  const micro = (fbm(x * 0.3, z * 0.3, 2) - 0.5) * 0.12 * smooth(0.4, 1, d);
  let h = 0;
  if (world === 0) {
    h = (fbm(x * 0.035, z * 0.035) - 0.35) * 7 + ridged(x * 0.011 + 3, z * 0.011) * 95 * smooth(-30, -130, z);
  } else if (world === 1) {
    h = (fbm(x * 0.03, z * 0.03) - 0.3) * 11 + ridged(x * 0.01, z * 0.01 + 7) * 70 * smooth(-80, -170, z);
    const lake = Math.hypot(x - 24, z + 28);
    h = h * smooth(9, 16, lake) - 2.2 * (1 - smooth(4, 12, lake));
  } else if (world === 2) {
    const dune = Math.pow(Math.sin(x * 0.07 + fbm(x * 0.01, z * 0.02) * 6 + z * 0.02) * 0.5 + 0.5, 2.2);
    h = dune * 6 + (fbm(x * 0.02, z * 0.02) - 0.4) * 6;
    const m = fbm(x * 0.012 + 9, z * 0.012);
    const mesa = smooth(0.5, 0.56, m) * (34 + Math.floor(m * 6) * 6) * smooth(-40, -100, z);
    h = Math.max(h, mesa);
    const oasis = Math.hypot(x + 22, z + 26);
    h = h * smooth(8, 15, oasis) - 1.6 * (1 - smooth(3, 9, oasis));
  } else if (world === 3) {
    h = (fbm(x * 0.04, z * 0.04) - 0.3) * 6 + ridged(x * 0.014, z * 0.014 + 2) * 55 * smooth(-50, -140, z);
    const r = Math.hypot(x + 25, z + 150);
    h = Math.max(h, 95 - r * 1.15 - (r < 14 ? (14 - r) * 1.6 : 0));
    // lava channels
    const ch = Math.abs(fbm(x * 0.018 + 4, z * 0.018) - 0.5);
    h += 0.8 - 3 * (1 - smooth(0.0, 0.05, ch)) * smooth(-10, -30, z);
  }
  return h * open + micro;
}

interface Palette { base: THREE.Color[]; slope: THREE.Color; peak?: THREE.Color; peakH?: number; low?: THREE.Color; lowH?: number }
const C = (c: string) => new THREE.Color(c);
const PALETTES: Palette[] = [
  { base: [C('#f4f8fc'), C('#e4edf6'), C('#eef4fa')], slope: C('#69788a'), low: C('#d4e4f2'), lowH: -0.5 },
  { base: [C('#5b9e3a'), C('#74b347'), C('#4f8d34')], slope: C('#7a756a'), peak: C('#f1f4f7'), peakH: 48, low: C('#8a7552'), lowH: -0.6 },
  { base: [C('#ebc78c'), C('#e2b675'), C('#f1d29e')], slope: C('#bd7849'), low: C('#9c8a5a'), lowH: -0.6 },
  { base: [C('#3a2e2c'), C('#2c2322'), C('#463431')], slope: C('#1f1818'), low: C('#ff6a1a'), lowH: -0.2 },
];

function terrain(world: number): THREE.Mesh {
  const W = 340, D = 270, SX = 210, SZ = 170;
  const geo = new THREE.PlaneGeometry(W, D, SX, SZ);
  geo.rotateX(-Math.PI / 2);
  geo.translate(0, 0, -D / 2 + 40);
  const pos = geo.attributes.position as THREE.BufferAttribute;
  for (let i = 0; i < pos.count; i++) pos.setY(i, heightAt(world, pos.getX(i), pos.getZ(i)));
  geo.computeVertexNormals();
  const nrm = geo.attributes.normal as THREE.BufferAttribute;
  const pal = PALETTES[world];
  const col = new Float32Array(pos.count * 3);
  const c = new THREE.Color();
  for (let i = 0; i < pos.count; i++) {
    const x = pos.getX(i), y = pos.getY(i), z = pos.getZ(i);
    const n = fbm(x * 0.08, z * 0.08, 3);
    const k = n * (pal.base.length - 1);
    const i0 = Math.floor(k), i1 = Math.min(pal.base.length - 1, i0 + 1);
    c.copy(pal.base[i0]).lerp(pal.base[i1], k - i0);
    const slope = 1 - nrm.getY(i);
    c.lerp(pal.slope, smooth(0.22, 0.42, slope + (n - 0.5) * 0.12));
    if (pal.peak && y > pal.peakH! - 10) c.lerp(pal.peak, smooth(pal.peakH! - 8, pal.peakH! + 4, y + n * 8) * (1 - smooth(0.55, 0.75, slope)));
    if (pal.low && y < pal.lowH!) c.lerp(pal.low, smooth(pal.lowH!, pal.lowH! - 0.8, y));
    // subtle large scale value variation keeps big surfaces from looking flat
    c.multiplyScalar(0.92 + fbm(x * 0.015, z * 0.015, 2) * 0.16);
    col.set([c.r, c.g, c.b], i * 3);
  }
  geo.setAttribute('color', new THREE.BufferAttribute(col, 3));
  const mat = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: world === 0 ? 0.8 : 0.95, metalness: 0 });
  const mesh = new THREE.Mesh(geo, mat);
  mesh.receiveShadow = true;
  return mesh;
}

// ---------------------------------------------------------------- props
const windTime = { value: 0 };
function windy(mat: THREE.Material, strength: number) {
  mat.onBeforeCompile = (sh) => {
    sh.uniforms.uTime = windTime;
    sh.vertexShader = 'uniform float uTime;\n' + sh.vertexShader.replace('#include <begin_vertex>', `#include <begin_vertex>
#ifdef USE_INSTANCING
  vec3 ip = instanceMatrix[3].xyz;
#else
  vec3 ip = vec3(0.0);
#endif
  float sway = max(position.y, 0.0) * ${strength.toFixed(4)};
  transformed.x += sin(uTime * 1.4 + ip.x * 0.35 + ip.z * 0.2) * sway;
  transformed.z += cos(uTime * 1.1 + ip.x * 0.2 + ip.z * 0.3) * sway * 0.6;`);
  };
  mat.customProgramCacheKey = () => `wind${strength}`;
}

interface Spec { names: string[]; count: number; scale: [number, number]; area?: 'near' | 'mid' | 'far' | 'all'; slopeMax?: number; tint?: string; tex?: THREE.Texture; wind?: number; shadow?: boolean; sink?: number }

// The ladder clearing, the menu spot to its left and the camera's line of sight stay free of props.
const keepClear = (x: number, z: number) => (x > -17 && x < 10 && z > -14) || (z > 10 && Math.abs(x) < 12);

class Scatter {
  private sets = new Map<string, { spec: Spec; mats: THREE.Matrix4[] }>();
  constructor(private ground: (x: number, z: number) => number | null) {}

  add(spec: Spec, sample?: () => [number, number]) {
    const area = spec.area ?? 'all';
    const [zMin, zMax, xr] = area === 'near' ? [-24, 22, 30] : area === 'mid' ? [-55, 10, 60] : area === 'far' ? [-130, -35, 120] : [-110, 22, 90];
    let placed = 0, tries = 0;
    while (placed < spec.count && tries++ < spec.count * 30) {
      const [x, z] = sample ? sample() : [range(-xr, xr), range(zMin, zMax)];
      if (keepClear(x, z)) continue;
      const y = this.ground(x, z);
      if (y === null) continue;
      if (spec.slopeMax !== undefined) {
        const e = 1.2;
        const dx = (this.ground(x + e, z) ?? y) - (this.ground(x - e, z) ?? y), dz = (this.ground(x, z + e) ?? y) - (this.ground(x, z - e) ?? y);
        if (Math.hypot(dx, dz) / (2 * e) > spec.slopeMax) continue;
      }
      const name = spec.names[Math.floor(rnd() * spec.names.length)];
      const key = name + '|' + (spec.tint ?? '') + '|' + (spec.tex ? 't' : '') + (spec.shadow === false ? 'n' : '');
      if (!this.sets.has(key)) this.sets.set(key, { spec, mats: [] });
      const sc = range(spec.scale[0], spec.scale[1]);
      const m = new THREE.Matrix4().compose(
        new THREE.Vector3(x, y - (spec.sink ?? 0.05) * sc, z),
        new THREE.Quaternion().setFromEuler(new THREE.Euler(range(-0.04, 0.04), rnd() * Math.PI * 2, range(-0.04, 0.04))),
        new THREE.Vector3(sc, sc * range(0.9, 1.12), sc),
      );
      this.sets.get(key)!.mats.push(m);
      placed++;
    }
  }

  build(group: THREE.Group, owned: THREE.Material[]) {
    const tmp = new THREE.Matrix4();
    for (const [key, { spec, mats }] of this.sets) {
      const prop = assets.prop(key.split('|')[0]);
      for (const part of prop.parts) {
        let mat = part.material as THREE.MeshStandardMaterial;
        const foliage = mat.alphaTest > 0;
        if (spec.tint || spec.tex || (foliage && spec.wind)) {
          mat = mat.clone();
          if (spec.tint) mat.color.multiply(new THREE.Color(spec.tint));
          if (spec.tex && !foliage) mat.map = spec.tex;
          if (foliage && spec.wind) windy(mat, spec.wind);
          owned.push(mat);
        }
        const im = new THREE.InstancedMesh(part.geometry, mat, mats.length);
        mats.forEach((m, i) => im.setMatrixAt(i, tmp.multiplyMatrices(m, part.matrix)));
        im.computeBoundingSphere();
        im.castShadow = spec.shadow !== false;
        im.receiveShadow = true;
        group.add(im);
      }
    }
  }
}

// ---------------------------------------------------------------- set pieces
let cloudTex: THREE.CanvasTexture | null = null;
function cloudTexture() {
  if (cloudTex) return cloudTex;
  const c = document.createElement('canvas'); c.width = 256; c.height = 128;
  const g = c.getContext('2d')!;
  const old = s; s = 4242;
  for (let i = 0; i < 26; i++) {
    const x = 40 + rnd() * 176, y = 60 + rnd() * 30 - Math.sin(((x - 40) / 176) * Math.PI) * 25, r = 18 + rnd() * 26;
    const gr = g.createRadialGradient(x, y, 0, x, y, r);
    gr.addColorStop(0, 'rgba(255,255,255,0.9)'); gr.addColorStop(0.6, 'rgba(255,255,255,0.55)'); gr.addColorStop(1, 'rgba(255,255,255,0)');
    g.fillStyle = gr; g.beginPath(); g.arc(x, y, r, 0, Math.PI * 2); g.fill();
  }
  // soft shading on the underside
  g.globalCompositeOperation = 'source-atop';
  const sh = g.createLinearGradient(0, 40, 0, 120); sh.addColorStop(0, 'rgba(0,0,0,0)'); sh.addColorStop(1, 'rgba(90,110,140,0.35)');
  g.fillStyle = sh; g.fillRect(0, 0, 256, 128);
  s = old;
  cloudTex = new THREE.CanvasTexture(c); cloudTex.colorSpace = THREE.SRGBColorSpace;
  return cloudTex;
}

function cloudSprites(group: THREE.Group, n: number, color: string, yr: [number, number], zr: [number, number], animated: ((t: number, dt: number) => void)[], opacity = 0.9) {
  const mat = new THREE.SpriteMaterial({ map: cloudTexture(), color, transparent: true, opacity, depthWrite: false, fog: true });
  for (let i = 0; i < n; i++) {
    const sp = new THREE.Sprite(mat);
    const w = range(30, 70);
    sp.scale.set(w, w / 2, 1);
    sp.position.set(range(-160, 160), range(yr[0], yr[1]), range(zr[0], zr[1]));
    group.add(sp);
    const v = range(0.4, 1.2);
    animated.push((_t, dt) => { sp.position.x += dt * v; if (sp.position.x > 180) sp.position.x = -180; });
  }
}

function water(r: number, color: string, opacity = 0.88): THREE.Mesh {
  const m = new THREE.Mesh(new THREE.CircleGeometry(r, 48), new THREE.MeshStandardMaterial({ color, roughness: 0.06, metalness: 0.1, transparent: true, opacity }));
  m.rotation.x = -Math.PI / 2; m.receiveShadow = true;
  return m;
}

function cactus(mat: THREE.Material): THREE.Group {
  const g = new THREE.Group();
  const H = range(2.5, 4.5);
  const trunk = new THREE.Mesh(new THREE.CapsuleGeometry(0.32, H, 6, 12), mat); trunk.position.y = H / 2; g.add(trunk);
  const arms = 1 + Math.floor(rnd() * 2);
  for (let i = 0; i < arms; i++) {
    const side = i === 0 ? 1 : -1, ah = range(0.8, 1.5), y0 = range(H * 0.35, H * 0.6);
    const elbow = new THREE.Mesh(new THREE.CapsuleGeometry(0.2, 0.6, 4, 10), mat); elbow.rotation.z = Math.PI / 2; elbow.position.set(side * 0.55, y0, 0); g.add(elbow);
    const arm = new THREE.Mesh(new THREE.CapsuleGeometry(0.2, ah, 4, 10), mat); arm.position.set(side * 0.85, y0 + ah / 2, 0); g.add(arm);
  }
  g.traverse((o) => { (o as THREE.Mesh).castShadow = true; });
  return g;
}

/** Floating island: grassy noisy top, rocky stalactite underside. */
function islandMesh(r: number, grass: THREE.Color[], dirt: THREE.Color, rock: THREE.Color): THREE.Mesh {
  const seg = 40, rings = 8;
  const geo = new THREE.CylinderGeometry(r, r * 0.25, r * 1.6, seg, rings, false);
  geo.translate(0, -r * 0.8, 0);
  const pos = geo.attributes.position as THREE.BufferAttribute;
  const col: number[] = [];
  const c = new THREE.Color();
  const ox = range(0, 100);
  for (let i = 0; i < pos.count; i++) {
    const x = pos.getX(i), y = pos.getY(i), z = pos.getZ(i);
    const a = Math.atan2(z, x), t = -y / (r * 1.6);
    const wob = 1 + (fbm(Math.cos(a) * 2 + ox, Math.sin(a) * 2, 3) - 0.5) * 0.35;
    const drip = t > 0.15 ? 1 - Math.pow(vnoise(a * 3 + ox, 0) , 2) * 0.5 * t : 1;
    pos.setX(i, x * wob * drip); pos.setZ(i, z * wob * drip);
    if (y > -0.01) pos.setY(i, (fbm(x * 0.2 + ox, z * 0.2) - 0.5) * 0.6 * Math.min(1, (r - Math.hypot(x, z)) / 3));
    else pos.setY(i, y * (0.8 + vnoise(a * 4 + ox, 3) * 0.6));
    if (y > -0.01) c.copy(grass[Math.floor(hash(x, z) * grass.length)]);
    else if (t < 0.12) c.copy(dirt);
    else c.copy(rock).multiplyScalar(0.8 + vnoise(a * 6, y) * 0.4);
    col.push(c.r, c.g, c.b);
  }
  geo.setAttribute('color', new THREE.Float32BufferAttribute(col, 3));
  geo.computeVertexNormals();
  const m = new THREE.Mesh(geo, new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.95 }));
  m.castShadow = true; m.receiveShadow = true;
  return m;
}

export interface Env { group: THREE.Group; update(t: number, dt: number): void; dispose(): void }

/** Builds the backdrop for a world. The ladder stands at x=0, z=0. */
export function buildEnvironment(world: number, ladderTop: number): Env {
  s = 11 + world * 97; seed = world * 13 + 1;
  const group = new THREE.Group();
  const animated: ((t: number, dt: number) => void)[] = [(t) => { windTime.value = t; }];
  const owned: THREE.Material[] = [];
  const rocks = assets.rockTex, sandRock = assets.rockDesertTex;

  if (world < 4) {
    group.add(terrain(world));
    const sc = new Scatter((x, z) => heightAt(world, x, z));
    if (world === 0) {
      sc.add({ names: ['Pine_1', 'Pine_2', 'Pine_4', 'Pine_5'], count: 170, scale: [0.55, 1.05], area: 'all', slopeMax: 0.6, wind: 0.004, tint: '#e2efe9' });
      sc.add({ names: ['GiantPine_1', 'GiantPine_2'], count: 14, scale: [0.6, 0.85], area: 'mid', slopeMax: 0.4, wind: 0.002, tint: '#e2efe9' });
      sc.add({ names: ['DeadTree_1', 'DeadTree_2'], count: 10, scale: [0.4, 0.6], area: 'mid', tint: '#c9c3be' });
      sc.add({ names: ['Rock_Big_1', 'Rock_Big_2', 'Rock_Medium_1', 'Rock_Medium_3'], count: 40, scale: [0.6, 1.4], area: 'all', tint: '#dbe6f2', sink: 0.25 });
      sc.add({ names: ['Pebble_Round_1', 'Pebble_Round_2', 'Pebble_Square_1'], count: 40, scale: [3, 6], area: 'near', tint: '#c3cfdc', shadow: false });
    } else if (world === 1) {
      sc.add({ names: ['CommonTree_1', 'CommonTree_2'], count: 70, scale: [0.6, 1.0], area: 'all', slopeMax: 0.5, wind: 0.006 });
      sc.add({ names: ['Birch_1', 'Birch_2'], count: 24, scale: [0.5, 0.75], area: 'mid', slopeMax: 0.5, wind: 0.005 });
      sc.add({ names: ['TallThick_1', 'GiantPine_1'], count: 18, scale: [0.6, 0.9], area: 'far', slopeMax: 0.5, wind: 0.003 });
      sc.add({ names: ['Bush_Common', 'Bush_Large', 'Bush_Common_Flowers', 'Bush_Large_Flowers'], count: 70, scale: [0.6, 1.1], area: 'near', wind: 0.02 });
      sc.add({ names: ['Fern_1', 'Fern_2', 'Plant_1_Big', 'Plant_7_Big', 'Plant_2'], count: 70, scale: [0.7, 1.2], area: 'near', wind: 0.04, shadow: false });
      sc.add({ names: ['Flower_3_Group', 'Flower_4_Group', 'Flower_7_Group'], count: 70, scale: [0.6, 1.0], area: 'near', wind: 0.05, shadow: false });
      sc.add({ names: ['Grass_Common_Tall', 'Grass_Wide_Tall', 'Grass_Wispy_Tall'], count: 260, scale: [0.5, 0.9], area: 'near', wind: 0.08, shadow: false });
      sc.add({ names: ['Mushroom_RedCap', 'Mushroom_Common', 'Mushroom_Laetiporus'], count: 26, scale: [0.8, 1.4], area: 'near', shadow: false });
      sc.add({ names: ['Rock_Medium_1', 'Rock_Medium_2', 'Rock_Medium_4', 'Rock_Big_2'], count: 18, scale: [0.6, 1.2], area: 'mid', sink: 0.25 });
      const lake = water(12, '#3f9bc4'); lake.position.set(24, -0.7, -28); group.add(lake);
      const glint = new THREE.Mesh(new THREE.CircleGeometry(12, 48), new THREE.MeshBasicMaterial({ color: '#bfe9ff', transparent: true, opacity: 0.18, depthWrite: false }));
      glint.rotation.x = -Math.PI / 2; glint.position.set(24, -0.68, -28); group.add(glint);
      animated.push((t) => { (glint.material as THREE.MeshBasicMaterial).opacity = 0.12 + Math.sin(t * 1.3) * 0.06; });
    } else if (world === 2) {
      sc.add({ names: ['Rock_Big_1', 'Rock_Big_2', 'Rock_Medium_1', 'Rock_Medium_2', 'Rock_Medium_3', 'Rock_Medium_4'], count: 50, scale: [0.6, 1.6], area: 'all', tex: sandRock, sink: 0.3 });
      sc.add({ names: ['DeadTree_1', 'DeadTree_2', 'TwistedTree_1'], count: 12, scale: [0.35, 0.55], area: 'mid', tint: '#d8c2a2' });
      sc.add({ names: ['Grass_Wispy_Tall', 'Grass_Common_Tall'], count: 90, scale: [0.4, 0.7], area: 'near', tint: '#e8c27a', wind: 0.06, shadow: false });
      sc.add({ names: ['Bush_Long_1', 'Bush_Common'], count: 16, scale: [0.4, 0.7], area: 'near', tint: '#c9b77a', wind: 0.02 });
      sc.add({ names: ['Pebble_Round_1', 'Pebble_Square_1', 'Pebble_Square_2'], count: 50, scale: [3, 6], area: 'near', tex: sandRock, shadow: false });
      // oasis with palms (lush trees) and water
      const pool = water(9, '#2fb1c4'); pool.position.set(-22, -0.6, -26); group.add(pool);
      sc.add({ names: ['CommonTree_1', 'Bush_Large', 'Fern_1', 'Plant_1_Big'], count: 14, scale: [0.5, 0.9], wind: 0.01 }, () => { const a = rnd() * Math.PI * 2, r = range(9, 13); return [-22 + Math.cos(a) * r, -26 + Math.sin(a) * r]; });
      const cactusMat = new THREE.MeshStandardMaterial({ color: '#4f8a3a', roughness: 0.7 }); owned.push(cactusMat);
      for (let i = 0; i < 22; i++) {
        let x = range(-60, 60); const z = range(-60, 18);
        if (keepClear(x, z) || Math.abs(x) < 8) x += 16 * Math.sign(x || 1);
        const c = cactus(cactusMat); c.position.set(x, heightAt(2, x, z) - 0.1, z); c.rotation.y = rnd() * 6; c.scale.setScalar(range(0.7, 1.2)); group.add(c);
      }
    } else {
      sc.add({ names: ['DeadTree_1', 'DeadTree_2', 'TwistedTree_1', 'TwistedTree_2'], count: 36, scale: [0.35, 0.7], area: 'all', slopeMax: 0.6, tint: '#3b2c29' });
      sc.add({ names: ['Rock_Big_1', 'Rock_Big_2', 'Rock_Medium_1', 'Rock_Medium_2', 'Rock_Medium_3'], count: 60, scale: [0.6, 1.7], area: 'all', tint: '#4a3a37', sink: 0.3 });
      sc.add({ names: ['Pebble_Round_1', 'Pebble_Square_2'], count: 40, scale: [3, 6], area: 'near', tint: '#3d3130', shadow: false });
      // molten lava fills the channels carved into the terrain
      const lt = lavaTexture(); lt.repeat.set(30, 30);
      const lava = new THREE.Mesh(new THREE.PlaneGeometry(340, 270), new THREE.MeshStandardMaterial({ color: '#ff5a14', map: lt, emissive: '#ff5010', emissiveMap: lt, emissiveIntensity: 2.2, roughness: 0.5 }));
      lava.rotation.x = -Math.PI / 2; lava.position.set(0, -0.6, -95); group.add(lava);
      owned.push(lava.material as THREE.Material);
      animated.push((t) => { lt.offset.set(t * 0.01, t * 0.015); (lava.material as THREE.MeshStandardMaterial).emissiveIntensity = 2 + Math.sin(t * 1.7) * 0.4; });
      // glowing crater and plume
      const crater = new THREE.Sprite(new THREE.SpriteMaterial({ map: glowTexture('#ff8a3a'), color: '#ff7a2a', transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, fog: false }));
      crater.position.set(-25, 80, -150); crater.scale.set(70, 50, 1); group.add(crater);
      cloudSprites(group, 6, '#3a2a2a', [85, 110], [-160, -150], animated, 0.8);
      const glow = new THREE.PointLight('#ff6a2a', 40, 50, 1.6); glow.position.set(16, 3, -22); group.add(glow);
    }
    sc.build(group, owned);
    if (world !== 3) cloudSprites(group, 12, THEMES[world].cloudColor, [35, 80], [-190, -110], animated);
  } else {
    // Sky Islands: the ladder stands on a floating island among others above a sea of clouds.
    const grass = [C('#8fd26b'), C('#9fdc78'), C('#7fc35e')], dirt = C('#9b7653'), rock = C('#8a7a90');
    const islands: { x: number; y: number; z: number; r: number }[] = [{ x: 0, y: 0, z: 0, r: 13 }];
    for (let i = 0; i < 16; i++) {
      let x = range(-90, 90); const z = range(-140, -25);
      if (Math.abs(x) < 14 && z > -60) x += 26 * Math.sign(x || 1);
      islands.push({ x, y: range(-6, ladderTop + 35), z, r: range(4, 12) });
    }
    for (const isl of islands) {
      const m = islandMesh(isl.r, grass, dirt, rock); m.position.set(isl.x, isl.y, isl.z); group.add(m);
      if (isl !== islands[0]) { const ph = rnd() * 6, y0 = isl.y; animated.push((t) => { m.position.y = y0 + Math.sin(t * 0.4 + ph) * 0.5; }); }
    }
    const home = islands[0];
    const onIsland = (x: number, z: number) => (Math.hypot(x - home.x, z - home.z) < home.r - 1.5 ? 0 : null);
    const sc = new Scatter(onIsland);
    sc.add({ names: ['CherryBlossom_1', 'CherryBlossom_2'], count: 5, scale: [0.45, 0.6], wind: 0.004 }, () => [range(-12, 12), range(-12, 6)]);
    sc.add({ names: ['Bush_Common_Flowers', 'Bush_Large_Flowers'], count: 10, scale: [0.6, 0.9], wind: 0.02 }, () => [range(-12, 12), range(-12, 12)]);
    sc.add({ names: ['Flower_3_Group', 'Flower_4_Group', 'Flower_7_Group'], count: 40, scale: [0.6, 1], wind: 0.05, shadow: false }, () => [range(-12, 12), range(-12, 12)]);
    sc.add({ names: ['Grass_Common_Tall', 'Grass_Wispy_Tall'], count: 90, scale: [0.4, 0.7], wind: 0.08, shadow: false }, () => [range(-12, 12), range(-12, 12)]);
    sc.add({ names: ['Rock_Medium_1', 'Rock_Medium_2'], count: 4, scale: [0.5, 0.8], sink: 0.3 }, () => [range(-12, 12), range(-12, 4)]);
    sc.build(group, owned);
    // cherry trees and stones on the distant islands (cheap: one instanced set)
    const far = new Scatter(() => 0);
    for (const isl of islands.slice(1)) {
      const n = Math.max(1, Math.round(isl.r / 4));
      far.add({ names: ['CherryBlossom_1', 'CherryBlossom_2', 'CommonTree_1'], count: n, scale: [isl.r / 22, isl.r / 16], shadow: false }, () => [isl.x + range(-isl.r, isl.r) * 0.5, isl.z + range(-isl.r, isl.r) * 0.5]);
    }
    // place far trees at island heights
    const holder = new THREE.Group(); far.build(holder, owned);
    holder.children.forEach((o) => {
      const im = o as THREE.InstancedMesh, m = new THREE.Matrix4(), p = new THREE.Vector3();
      for (let i = 0; i < im.count; i++) {
        im.getMatrixAt(i, m); p.setFromMatrixPosition(m);
        const isl = islands.slice(1).reduce((b, c) => (Math.hypot(c.x - p.x, c.z - p.z) < Math.hypot(b.x - p.x, b.z - p.z) ? c : b));
        m.elements[13] += isl.y; im.setMatrixAt(i, m);
      }
      im.instanceMatrix.needsUpdate = true; im.computeBoundingSphere();
    });
    group.add(holder);
    // cloud sea
    cloudSprites(group, 40, '#ffffff', [-30, -14], [-200, 20], animated, 0.95);
    cloudSprites(group, 14, '#ffffff', [20, ladderTop + 60], [-180, -60], animated, 0.85);
  }

  return {
    group,
    update(t, dt) { for (const a of animated) a(t, dt); },
    dispose() {
      group.traverse((o) => {
        const m = o as THREE.Mesh;
        // Prop geometries are shared from the asset cache; only free what this world created.
        if (m.geometry && !(o as THREE.InstancedMesh).isInstancedMesh && !(o as THREE.Sprite).isSprite) m.geometry.dispose();
        if ((o as THREE.InstancedMesh).isInstancedMesh) (o as THREE.InstancedMesh).dispose();
        const mat = m.material as THREE.Material | undefined;
        if (mat && !(o as THREE.InstancedMesh).isInstancedMesh && !(o as THREE.Sprite).isSprite) mat.dispose();
      });
      for (const m of owned) m.dispose();
    },
  };
}
