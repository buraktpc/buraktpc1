import * as THREE from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { lavaTexture, noiseTexture, stoneTexture, waterTexture } from './textures';

export interface Theme {
  skyTop: string; skyBottom: string; fog: string; fogNear: number; fogFar: number;
  sun: string; sunIntensity: number; hemiSky: string; hemiGround: string; ambient: number;
  ground: string; ladder: 'wood' | 'stone' | 'basalt' | 'crystal';
  particles: { color: string; count: number; size: number; speed: number; rise: boolean; drift: number };
  tile: string; tileFound: string;
}

export const THEMES: Theme[] = [
  { skyTop: '#5d9fd6', skyBottom: '#e6f2fb', fog: '#d6e7f4', fogNear: 30, fogFar: 170, sun: '#fff1dc', sunIntensity: 2.4, hemiSky: '#cfe6ff', hemiGround: '#8aa0b8', ambient: 0.9,
    ground: '#f3f7fb', ladder: 'wood', particles: { color: '#ffffff', count: 700, size: 0.22, speed: 1.1, rise: false, drift: 0.6 }, tile: '#e3f1fa', tileFound: '#ffd447' },
  { skyTop: '#62b7e6', skyBottom: '#eefad8', fog: '#d4ecc6', fogNear: 30, fogFar: 160, sun: '#fff3c8', sunIntensity: 2.5, hemiSky: '#d8f5ff', hemiGround: '#5e8a3e', ambient: 0.9,
    ground: '#6cb84f', ladder: 'wood', particles: { color: '#fff7a8', count: 160, size: 0.25, speed: 0.25, rise: true, drift: 1.2 }, tile: '#eef7e4', tileFound: '#ffd447' },
  { skyTop: '#f09a4f', skyBottom: '#fde9c9', fog: '#f4d7ad', fogNear: 28, fogFar: 160, sun: '#ffe2b0', sunIntensity: 2.8, hemiSky: '#ffe6c2', hemiGround: '#b98a4e', ambient: 0.85,
    ground: '#e9c27c', ladder: 'stone', particles: { color: '#f7deb0', count: 260, size: 0.16, speed: 0.6, rise: false, drift: 2.2 }, tile: '#fbf0db', tileFound: '#ffcf3f' },
  { skyTop: '#2a1424', skyBottom: '#b2472b', fog: '#6b2b22', fogNear: 25, fogFar: 140, sun: '#ffb37a', sunIntensity: 2.2, hemiSky: '#ff9b6b', hemiGround: '#2a1616', ambient: 0.7,
    ground: '#3d2b2a', ladder: 'basalt', particles: { color: '#ffae3d', count: 260, size: 0.2, speed: 0.9, rise: true, drift: 0.5 }, tile: '#f4e3d8', tileFound: '#ffb53f' },
  { skyTop: '#7db8ff', skyBottom: '#ffe3f1', fog: '#e9ecff', fogNear: 35, fogFar: 190, sun: '#fff4e6', sunIntensity: 2.4, hemiSky: '#ffffff', hemiGround: '#b6a8e0', ambient: 1.0,
    ground: '#89d36a', ladder: 'crystal', particles: { color: '#ffffff', count: 220, size: 0.22, speed: 0.3, rise: true, drift: 0.9 }, tile: '#f3f0ff', tileFound: '#ffd447' },
];

const std = (color: string, o: Partial<THREE.MeshStandardMaterialParameters> = {}) =>
  new THREE.MeshStandardMaterial({ color, roughness: 0.85, metalness: 0, ...o });

let s = 1;
const rnd = () => ((s = (s * 16807) % 2147483647) / 2147483647);
const range = (a: number, b: number) => a + rnd() * (b - a);

/** A craggy mountain with vertex-coloured snow cap. */
function mountain(h: number, r: number, rock: string, cap: string | null, capLine = 0.55): THREE.Mesh {
  const geo = new THREE.ConeGeometry(r, h, 9, 6, false);
  const pos = geo.attributes.position as THREE.BufferAttribute;
  const colors: number[] = [];
  const cr = new THREE.Color(rock), cc = new THREE.Color(cap ?? rock);
  for (let i = 0; i < pos.count; i++) {
    const y = pos.getY(i);
    const t = (y + h / 2) / h;
    if (t < 0.98) {
      const k = 1 + (rnd() - 0.5) * 0.28 * (1 - t * 0.5);
      pos.setX(i, pos.getX(i) * k); pos.setZ(i, pos.getZ(i) * k);
      pos.setY(i, y + (rnd() - 0.5) * h * 0.04);
    }
    const snow = cap && t > capLine + (rnd() - 0.5) * 0.12;
    const c = snow ? cc : cr.clone().multiplyScalar(0.85 + rnd() * 0.25);
    colors.push(c.r, c.g, c.b);
  }
  geo.setAttribute('color', new THREE.Float32BufferAttribute(colors, 3));
  geo.computeVertexNormals();
  const m = new THREE.Mesh(geo.toNonIndexed(), new THREE.MeshStandardMaterial({ vertexColors: true, flatShading: true, roughness: 0.95 }));
  (m.geometry as THREE.BufferGeometry).computeVertexNormals();
  m.position.y = h / 2 - 2;
  return m;
}

function pineGeometry(snowy: boolean, leaf: string): THREE.BufferGeometry {
  const parts: THREE.BufferGeometry[] = [];
  const paint = (g: THREE.BufferGeometry, color: string) => {
    const c = new THREE.Color(color);
    const n = g.attributes.position.count;
    g.setAttribute('color', new THREE.Float32BufferAttribute(new Array(n).fill(0).flatMap(() => [c.r, c.g, c.b]), 3));
    return g;
  };
  const trunk = new THREE.CylinderGeometry(0.15, 0.22, 1.2, 6).toNonIndexed(); trunk.translate(0, 0.6, 0); parts.push(paint(trunk, '#6b4426'));
  for (let i = 0; i < 3; i++) {
    const cone = new THREE.ConeGeometry(1.25 - i * 0.3, 1.5, 7).toNonIndexed();
    cone.translate(0, 1.4 + i * 0.85, 0);
    parts.push(paint(cone, leaf));
    if (snowy) {
      const cap = new THREE.ConeGeometry(0.75 - i * 0.18, 0.55, 7).toNonIndexed();
      cap.translate(0, 1.95 + i * 0.85, 0);
      parts.push(paint(cap, '#f6fbff'));
    }
  }
  const g = mergeGeometries(parts)!;
  g.computeVertexNormals();
  return g;
}

function scatter(geo: THREE.BufferGeometry, mat: THREE.Material, n: number, place: (i: number) => [number, number, number, number]): THREE.InstancedMesh {
  const im = new THREE.InstancedMesh(geo, mat, n);
  const m = new THREE.Matrix4(), q = new THREE.Quaternion(), e = new THREE.Euler();
  for (let i = 0; i < n; i++) {
    const [x, y, z, sc] = place(i);
    e.set(0, rnd() * Math.PI * 2, 0); q.setFromEuler(e);
    m.compose(new THREE.Vector3(x, y, z), q, new THREE.Vector3(sc, sc * range(0.9, 1.2), sc));
    im.setMatrixAt(i, m);
  }
  im.castShadow = true; im.receiveShadow = true;
  return im;
}

function cloud(color = '#ffffff', opacity = 0.95): THREE.Group {
  const g = new THREE.Group();
  const mat = std(color, { roughness: 1, transparent: opacity < 1, opacity, flatShading: true });
  const n = 4 + Math.floor(rnd() * 3);
  for (let i = 0; i < n; i++) {
    const m = new THREE.Mesh(new THREE.IcosahedronGeometry(range(1.2, 2.2), 1), mat);
    m.position.set(i * 1.6 - n * 0.8, range(-0.3, 0.6), range(-0.6, 0.6));
    g.add(m);
  }
  return g;
}

export interface Env { group: THREE.Group; update(t: number, dt: number): void; dispose(): void }

/** Builds the decorative backdrop for a world. Ladder sits at x=0, z=0 in front. */
export function buildEnvironment(world: number, ladderTop: number): Env {
  s = 11 + world * 97;
  const th = THEMES[world];
  const group = new THREE.Group();
  const animated: ((t: number, dt: number) => void)[] = [];

  // Ground in front/around the ladder base.
  const groundMat = new THREE.MeshStandardMaterial({ color: th.ground, roughness: 1, map: noiseTexture(th.ground, world === 3 ? '#1d1212' : '#ffffff', 128, 900) });
  groundMat.map!.repeat.set(20, 20);
  const ground = new THREE.Mesh(new THREE.CircleGeometry(160, 48), groundMat);
  ground.rotation.x = -Math.PI / 2; ground.receiveShadow = true;
  group.add(ground);

  const far = (n: number, rock: string, cap: string | null, z0: number, z1: number, hMin: number, hMax: number, spread = 140) => {
    for (let i = 0; i < n; i++) {
      const h = range(hMin, hMax);
      const m = mountain(h, h * range(0.55, 0.8), rock, cap);
      m.position.x = range(-spread, spread); m.position.z = range(z0, z1);
      if (Math.abs(m.position.x) < 12 && m.position.z > -40) m.position.x += 26 * Math.sign(m.position.x || 1);
      m.rotation.y = rnd() * 6;
      group.add(m);
    }
  };

  if (world === 0) {
    far(9, '#7d8ea6', '#f7fbff', -150, -90, 60, 110);
    far(10, '#8c9bb0', '#ffffff', -85, -45, 30, 60);
    // snowy rocks near ladder
    const rockMat = new THREE.MeshStandardMaterial({ color: '#9aa8b8', flatShading: true, roughness: 1 });
    for (let i = 0; i < 14; i++) {
      const r = new THREE.Mesh(new THREE.DodecahedronGeometry(range(0.8, 2.6), 0), rockMat);
      r.position.set(range(-22, 22), 0.3, range(-26, -4)); if (Math.abs(r.position.x) < 5) r.position.x += 9;
      r.castShadow = true; r.receiveShadow = true; group.add(r);
      const snowCap = new THREE.Mesh(new THREE.SphereGeometry(r.geometry.boundingSphere?.radius ?? 1, 8, 4, 0, Math.PI * 2, 0, 1.1), std('#ffffff'));
      r.geometry.computeBoundingSphere(); snowCap.scale.setScalar(0.9);
      snowCap.position.copy(r.position).add(new THREE.Vector3(0, 0.25, 0)); group.add(snowCap);
    }
    const pines = scatter(pineGeometry(true, '#2f5d4a'), new THREE.MeshStandardMaterial({ vertexColors: true, flatShading: true, roughness: 0.9 }), 90,
      () => { let x = range(-60, 60); const z = range(-70, -8); if (Math.abs(x) < 7) x += 14 * Math.sign(x || 1); return [x, 0, z, range(1.1, 2.6)]; });
    group.add(pines);
    // ice cave: dark arch with glowing crystals
    const cave = new THREE.Group();
    const arch = new THREE.Mesh(new THREE.TorusGeometry(6, 2.6, 8, 14, Math.PI), new THREE.MeshStandardMaterial({ color: '#a9d4ef', roughness: 0.3, metalness: 0.1, flatShading: true }));
    cave.add(arch);
    const hole = new THREE.Mesh(new THREE.CircleGeometry(5, 20, 0, Math.PI), new THREE.MeshBasicMaterial({ color: '#1c3a5c' }));
    hole.position.z = -0.5; cave.add(hole);
    for (let i = 0; i < 9; i++) {
      const c = new THREE.Mesh(new THREE.ConeGeometry(0.35, range(1, 2.4), 5), new THREE.MeshStandardMaterial({ color: '#bff3ff', emissive: '#58c8ff', emissiveIntensity: 0.6, roughness: 0.2 }));
      c.rotation.z = Math.PI; c.position.set(-4.5 + i * 1.1, range(3.3, 4.5), 0.6); cave.add(c);
    }
    cave.position.set(-20, 0, -34); cave.rotation.y = 0.35; group.add(cave);
    // glacier shelf
    const glacier = new THREE.Mesh(new THREE.BoxGeometry(40, 6, 10), new THREE.MeshStandardMaterial({ color: '#cfeaff', roughness: 0.25, metalness: 0.05, flatShading: true }));
    glacier.position.set(34, 1, -55); glacier.rotation.y = -0.3; group.add(glacier);
  } else if (world === 1) {
    // green hills, giant trees, waterfall, wooden bridge
    const hillMat = new THREE.MeshStandardMaterial({ color: '#4f9a45', flatShading: true, roughness: 1 });
    for (let i = 0; i < 14; i++) {
      const h = new THREE.Mesh(new THREE.SphereGeometry(range(14, 30), 10, 6, 0, Math.PI * 2, 0, Math.PI / 2), hillMat);
      h.scale.y = range(0.4, 0.9); h.position.set(range(-120, 120), -2, range(-150, -55)); group.add(h);
    }
    far(5, '#5b7f6a', '#e8f2ff', -170, -140, 70, 100, 160);
    const trunkMat = std('#6a4527', { map: stoneTexture('#6a4527', '#4a2e18') });
    const leafMat = new THREE.MeshStandardMaterial({ color: '#3d9a46', flatShading: true, roughness: 0.9 });
    const leafMat2 = new THREE.MeshStandardMaterial({ color: '#5fb94a', flatShading: true, roughness: 0.9 });
    for (let i = 0; i < 26; i++) {
      const t = new THREE.Group();
      const H = range(6, 14);
      const tr = new THREE.Mesh(new THREE.CylinderGeometry(0.4, 0.8, H, 7), trunkMat); tr.position.y = H / 2; tr.castShadow = true; t.add(tr);
      for (let k = 0; k < 4; k++) {
        const b = new THREE.Mesh(new THREE.IcosahedronGeometry(range(2, 3.6), 0), k % 2 ? leafMat : leafMat2);
        b.position.set(range(-1.8, 1.8), H + range(-1, 1.5), range(-1.8, 1.8)); b.castShadow = true; t.add(b);
      }
      let x = range(-50, 50); if (Math.abs(x) < 8) x += 16 * Math.sign(x || 1);
      t.position.set(x, 0, range(-60, -8)); group.add(t);
    }
    // cliff + waterfall
    const cliff = new THREE.Mesh(new THREE.BoxGeometry(30, 34, 8), new THREE.MeshStandardMaterial({ color: '#7d7a6e', flatShading: true, map: stoneTexture('#7d7a6e', '#55534b') }));
    cliff.position.set(18, 15, -48); group.add(cliff);
    const wtex = waterTexture();
    const fall = new THREE.Mesh(new THREE.PlaneGeometry(6, 32), new THREE.MeshStandardMaterial({ map: wtex, transparent: true, opacity: 0.92, roughness: 0.1, emissive: '#5fb7e8', emissiveIntensity: 0.25 }));
    fall.position.set(14, 15, -43.9); group.add(fall);
    animated.push((_t, dt) => { wtex.offset.y += dt * 0.8; });
    const pool = new THREE.Mesh(new THREE.CircleGeometry(9, 24), new THREE.MeshStandardMaterial({ color: '#58b4e0', roughness: 0.1, metalness: 0.2 }));
    pool.rotation.x = -Math.PI / 2; pool.position.set(14, 0.05, -38); group.add(pool);
    // wooden bridge
    const plank = std('#9a6a3a');
    const bridge = new THREE.Group();
    for (let i = 0; i < 14; i++) { const p = new THREE.Mesh(new THREE.BoxGeometry(0.7, 0.15, 3), plank); p.position.set(i * 0.8 - 5.2, -Math.sin((i / 13) * Math.PI) * 0.8, 0); bridge.add(p); }
    bridge.position.set(-18, 7, -30); group.add(bridge);
    for (const x of [-24, -12]) { const post = new THREE.Mesh(new THREE.CylinderGeometry(1.6, 2, 8, 7), new THREE.MeshStandardMaterial({ color: '#7f7768', flatShading: true })); post.position.set(x, 3, -30); group.add(post); }
  } else if (world === 2) {
    // dunes, ruins, oasis
    const duneMat = new THREE.MeshStandardMaterial({ color: '#e6bb72', flatShading: false, roughness: 1 });
    for (let i = 0; i < 18; i++) {
      const d = new THREE.Mesh(new THREE.SphereGeometry(range(10, 28), 16, 8, 0, Math.PI * 2, 0, Math.PI / 2), duneMat);
      d.scale.set(1.6, range(0.25, 0.5), 1); d.rotation.y = range(-0.5, 0.5);
      d.position.set(range(-130, 130), -1, range(-160, -30)); group.add(d);
    }
    const stoneMat = new THREE.MeshStandardMaterial({ color: '#cfa978', map: stoneTexture('#cfa978', '#9a7a52'), roughness: 0.95 });
    const ruins = new THREE.Group();
    for (let i = 0; i < 7; i++) {
      const h = i % 3 === 1 ? range(2, 4) : range(6, 9);
      const col = new THREE.Mesh(new THREE.CylinderGeometry(0.8, 0.9, h, 10), stoneMat); col.position.set(i * 3.2 - 10, h / 2, 0); col.castShadow = true; ruins.add(col);
      const cap = new THREE.Mesh(new THREE.BoxGeometry(2.2, 0.6, 2.2), stoneMat); cap.position.set(col.position.x, h + 0.3, 0); ruins.add(cap);
    }
    const lintel = new THREE.Mesh(new THREE.BoxGeometry(8, 1, 2), stoneMat); lintel.position.set(-8.4, 9.6, 0); ruins.add(lintel);
    ruins.position.set(-22, 0, -30); ruins.rotation.y = 0.4; group.add(ruins);
    // pyramid-ish temple far
    const temple = new THREE.Mesh(new THREE.ConeGeometry(30, 34, 4), stoneMat); temple.position.set(40, 15, -120); temple.rotation.y = 0.6; group.add(temple);
    // oasis
    const water = new THREE.Mesh(new THREE.CircleGeometry(7, 24), new THREE.MeshStandardMaterial({ color: '#3cb6c9', roughness: 0.05, metalness: 0.3 }));
    water.rotation.x = -Math.PI / 2; water.position.set(20, 0.06, -26); group.add(water);
    const palmLeaf = new THREE.MeshStandardMaterial({ color: '#3f9a3a', side: THREE.DoubleSide, flatShading: true });
    const palmTrunk = std('#8c6a3e');
    for (let i = 0; i < 6; i++) {
      const p = new THREE.Group(); const H = range(5, 8);
      const tr = new THREE.Mesh(new THREE.CylinderGeometry(0.22, 0.35, H, 6), palmTrunk); tr.position.y = H / 2; tr.rotation.z = range(-0.15, 0.15); p.add(tr);
      for (let k = 0; k < 7; k++) {
        const leaf = new THREE.Mesh(new THREE.PlaneGeometry(0.9, 3.6, 1, 4), palmLeaf);
        leaf.position.y = H; leaf.rotation.set(-1.0, (k / 7) * Math.PI * 2, 0); leaf.translateY(1.6); p.add(leaf);
      }
      const a = (i / 6) * Math.PI * 2; p.position.set(20 + Math.cos(a) * 8.5, 0, -26 + Math.sin(a) * 8.5); group.add(p);
    }
  } else if (world === 3) {
    far(8, '#3a2626', null, -150, -70, 40, 80);
    // central volcano with glowing crater
    const v = mountain(70, 55, '#3b2424', null); v.position.set(-10, 33, -130); group.add(v);
    const glow = new THREE.Mesh(new THREE.SphereGeometry(8, 16, 8), new THREE.MeshBasicMaterial({ color: '#ff7a2a' })); glow.position.set(-10, 68, -130); group.add(glow);
    const lt = lavaTexture();
    const lavaMat = new THREE.MeshStandardMaterial({ map: lt, emissive: '#ff4d10', emissiveMap: lt, emissiveIntensity: 1.6, roughness: 0.6 });
    lt.repeat.set(4, 4);
    const lake = new THREE.Mesh(new THREE.CircleGeometry(14, 32), lavaMat); lake.rotation.x = -Math.PI / 2; lake.position.set(20, 0.08, -34); group.add(lake);
    const river = new THREE.Mesh(new THREE.PlaneGeometry(5, 60), lavaMat); river.rotation.x = -Math.PI / 2; river.position.set(-16, 0.07, -60); river.rotation.z = 0.3; group.add(river);
    animated.push((t) => { lt.offset.set(t * 0.02, t * 0.03); lavaMat.emissiveIntensity = 1.4 + Math.sin(t * 2) * 0.3; });
    const lavaLight = new THREE.PointLight('#ff6a2a', 60, 60, 1.6); lavaLight.position.set(18, 4, -30); group.add(lavaLight);
    const rockMat = new THREE.MeshStandardMaterial({ color: '#5a2a22', flatShading: true, roughness: 1 });
    for (let i = 0; i < 22; i++) {
      const h = range(4, 14);
      const r = new THREE.Mesh(new THREE.ConeGeometry(range(1.5, 3.5), h, 5), rockMat);
      let x = range(-45, 45); if (Math.abs(x) < 7) x += 14 * Math.sign(x || 1);
      r.position.set(x, h / 2 - 0.5, range(-60, -8)); r.rotation.y = rnd() * 6; r.castShadow = true; group.add(r);
    }
    // cave mouth
    const cave = new THREE.Mesh(new THREE.TorusGeometry(6, 3, 6, 12, Math.PI), rockMat); cave.position.set(-24, 0, -30); cave.rotation.y = 0.4; group.add(cave);
    const caveGlow = new THREE.Mesh(new THREE.CircleGeometry(5, 16, 0, Math.PI), new THREE.MeshBasicMaterial({ color: '#ff7b2e' })); caveGlow.position.set(-24, 0, -30.6); caveGlow.rotation.y = 0.4; group.add(caveGlow);
  } else {
    // floating islands, clouds, rainbow bridge, castle spires
    const grass = new THREE.MeshStandardMaterial({ color: '#7fd065', flatShading: true });
    const dirt = new THREE.MeshStandardMaterial({ color: '#a07a5a', flatShading: true });
    for (let i = 0; i < 14; i++) {
      const isl = new THREE.Group(); const r = range(3, 9);
      const top = new THREE.Mesh(new THREE.CylinderGeometry(r, r * 0.95, 1, 9), grass); isl.add(top);
      const bot = new THREE.Mesh(new THREE.ConeGeometry(r * 0.95, r * 1.6, 9), dirt); bot.rotation.x = Math.PI; bot.position.y = -r * 0.8 - 0.5; isl.add(bot);
      if (rnd() > 0.4) { const tr = new THREE.Mesh(new THREE.IcosahedronGeometry(r * 0.35, 0), new THREE.MeshStandardMaterial({ color: '#ff9ec7', flatShading: true })); tr.position.y = r * 0.5; isl.add(tr); }
      let x = range(-70, 70); if (Math.abs(x) < 10) x += 20 * Math.sign(x || 1);
      const baseY = range(4, ladderTop + 30);
      isl.position.set(x, baseY, range(-110, -20)); group.add(isl);
      const ph = rnd() * 6;
      animated.push((t) => { isl.position.y = baseY + Math.sin(t * 0.5 + ph) * 0.6; });
    }
    for (let i = 0; i < 22; i++) {
      const c = cloud('#ffffff', 0.95); c.position.set(range(-90, 90), range(-2, ladderTop + 40), range(-140, -18)); c.scale.setScalar(range(1, 2.6)); group.add(c);
      const sp = range(0.3, 0.8);
      animated.push((_t, dt) => { c.position.x += dt * sp; if (c.position.x > 100) c.position.x = -100; });
    }
    const colors = ['#ff6b6b', '#ffa94d', '#ffe066', '#69db7c', '#4dabf7', '#9775fa'];
    colors.forEach((col, i) => {
      const arc = new THREE.Mesh(new THREE.TorusGeometry(30 - i * 0.9, 0.45, 6, 48, Math.PI), new THREE.MeshBasicMaterial({ color: col, transparent: true, opacity: 0.75 }));
      arc.position.set(10, 0, -100); group.add(arc);
    });
    const castleMat = new THREE.MeshStandardMaterial({ color: '#f2ecff', roughness: 0.6 });
    const roofMat = new THREE.MeshStandardMaterial({ color: '#8c7cf0', flatShading: true });
    for (let i = 0; i < 5; i++) {
      const tw = new THREE.Mesh(new THREE.CylinderGeometry(2, 2.2, 14 + i * 3, 10), castleMat); tw.position.set(-40 + i * 5, 20 + i * 1.5, -95); group.add(tw);
      const roof = new THREE.Mesh(new THREE.ConeGeometry(2.8, 5, 10), roofMat); roof.position.set(tw.position.x, tw.position.y + (14 + i * 3) / 2 + 2.5, -95); group.add(roof);
    }
    ground.visible = false;
    // the ladder stands on its own island
    const home = new THREE.Group();
    const top = new THREE.Mesh(new THREE.CylinderGeometry(9, 8.5, 1.4, 12), grass); top.position.y = -0.7; home.add(top);
    const bot = new THREE.Mesh(new THREE.ConeGeometry(8.5, 14, 12), dirt); bot.rotation.x = Math.PI; bot.position.y = -8.4; home.add(bot);
    group.add(home);
  }

  // low drifting clouds/fog banks for depth (all worlds except sky which has its own)
  if (world !== 4) {
    const col = world === 3 ? '#5a3434' : '#ffffff';
    for (let i = 0; i < 10; i++) {
      const c = cloud(col, world === 3 ? 0.6 : 0.85); c.position.set(range(-100, 100), range(18, 45), range(-130, -60)); c.scale.setScalar(range(2, 4)); group.add(c);
      const sp = range(0.2, 0.6);
      animated.push((_t, dt) => { c.position.x += dt * sp; if (c.position.x > 110) c.position.x = -110; });
    }
  }

  return {
    group,
    update(t, dt) { for (const a of animated) a(t, dt); },
    dispose() {
      group.traverse((o) => {
        const m = o as THREE.Mesh;
        if (m.geometry) m.geometry.dispose();
        const mat = m.material as THREE.Material | THREE.Material[] | undefined;
        if (Array.isArray(mat)) mat.forEach((x) => x.dispose()); else mat?.dispose();
      });
    },
  };
}
