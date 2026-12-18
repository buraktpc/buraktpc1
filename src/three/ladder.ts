import * as THREE from 'three';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { glowTexture, letterTexture, stoneTexture, woodTexture } from './textures';
import { assets } from './assets';
import type { Theme } from './environment';

/** Vertical distance between word ledges. */
export const RUNG_GAP = 1.75;
export const FIRST_RUNG = 1.6;
/** x where the climber waits at the foot of the tower before the first word. */
export const CLIMBER_X = -2.4;
/** z of the walkway behind the letter tiles, and of the ladders behind each ledge. */
export const STAND_Z = -0.12;
export const LADDER_Z = -0.72;
export const CLIMB_Z = -0.5;
export const rungY = (i: number) => (i < 0 ? 0 : FIRST_RUNG + i * RUNG_GAP);
const TOP = 0.13;          // ledge top surface above rungY
const DEPTH = 0.9;

interface Tile { body: THREE.Mesh; face: THREE.Mesh; mat: THREE.MeshStandardMaterial; state: 'empty' | 'hint' | 'found'; anim: number }
interface Rung { plank: THREE.Object3D; tiles: Tile[]; y: number; shake: number; x0: number; x1: number }
interface Joker { group: THREE.Group; ch: string; taken: boolean; t: number }

// Tiles grow for short words and shrink to fit long ones.
const geoCache = new Map<number, [THREE.BufferGeometry, THREE.BufferGeometry]>();
function tileGeos(size: number) {
  const k = Math.round(size * 100);
  if (!geoCache.has(k)) geoCache.set(k, [new RoundedBoxGeometry(size, size, 0.22, 3, 0.07), new THREE.PlaneGeometry(size * 0.92, size * 0.92)]);
  return geoCache.get(k)!;
}
const isShared = (g: THREE.BufferGeometry) => [...geoCache.values()].some(([a, b]) => a === g || b === g);

interface LedgeStyle { body: THREE.Material; cap: THREE.Material; drip: THREE.Material; dripLen: number; ladder: THREE.Material; decor: string[]; decorScale: number; torch?: boolean }

function style(world: number, theme: Theme): LedgeStyle {
  const std = (c: string, o: Partial<THREE.MeshStandardMaterialParameters> = {}) => new THREE.MeshStandardMaterial({ color: c, roughness: 0.85, ...o });
  const wood = woodTexture();
  const ladder = theme.ladder === 'crystal' ? std('#f6f1ff', { roughness: 0.3, emissive: '#b9a8ff', emissiveIntensity: 0.25 })
    : theme.ladder === 'basalt' ? std('#5a4038', { map: woodTexture('#5a4038', '#2d201b') })
    : std('#ffffff', { map: wood });
  switch (world) {
    case 0: return { body: std('#ffffff', { map: stoneTexture('#8592a3', '#5d6878') }), cap: std('#f7fbff', { roughness: 0.6 }), drip: std('#cfeeff', { roughness: 0.15, metalness: 0.1, transparent: true, opacity: 0.9 }), dripLen: 0.45, ladder, decor: ['Pine_2', 'Pine_4'], decorScale: 0.13 };
    case 1: return { body: std('#ffffff', { map: woodTexture('#8a5a32', '#5a3a1e') }), cap: std('#5fae3e'), drip: std('#4f8f34'), dripLen: 0.3, ladder, decor: ['Bush_Common_Flowers', 'Flower_3_Group', 'Fern_1'], decorScale: 0.35 };
    case 2: return { body: std('#ffffff', { map: stoneTexture('#d6a46a', '#a8784a') }), cap: std('#eccb92'), drip: std('#c9955e'), dripLen: 0.22, ladder, decor: ['Rock_Medium_1', 'Grass_Wispy_Tall'], decorScale: 0.2 };
    case 3: return { body: std('#ffffff', { map: stoneTexture('#3d2e2b', '#221817') }), cap: std('#2a201e'), drip: std('#ff6a1a', { emissive: '#ff4a10', emissiveIntensity: 1.6 }), dripLen: 0.2, ladder, decor: [], decorScale: 0, torch: true };
    default: return { body: std('#f4f0ff', { roughness: 0.5 }), cap: std('#bfe7a0'), drip: std('#c9b8ff', { roughness: 0.2, emissive: '#a993ff', emissiveIntensity: 0.3 }), dripLen: 0.35, ladder, decor: ['Flower_4_Group', 'Bush_Common_Flowers'], decorScale: 0.35 };
  }
}

/**
 * The word tower: one floating ledge per word, stacked and staggered, joined by
 * short ladders. Letter tiles sit along the front of each ledge.
 */
export class Ladder3D {
  group = new THREE.Group();
  rungs: Rung[] = [];
  summitY = 0;
  flag!: THREE.Group;
  /** ladderX[k] leads from level k-1 (or the ground) up to level k; k = words.length is the summit. */
  ladderX: number[] = [];
  private jokers = new Map<number, Joker>();
  private active = -1;
  private time = 0;
  private st: LedgeStyle;
  private torches: THREE.Sprite[] = [];

  constructor(words: string[], private theme: Theme, letters: (i: number, p: number) => string, world = 0) {
    this.st = style(world, theme);
    const n = words.length;
    const spans: [number, number][] = [[-4.5, 4.5]];  // ground
    words.forEach((w, i) => {
      const y = rungY(i);
      const gap = Math.min(0.78, 4.6 / w.length);
      const TILE = gap * 0.9;
      const W = Math.min(7.0, w.length * gap + 2.1);
      const cx = (i % 2 ? 0.3 : -0.3) + 0.2;
      const x0 = cx - W / 2, x1 = cx + W / 2;
      spans.push([x0, x1]);
      const plank = this.ledge(W, y, cx, i);
      const tiles: Tile[] = [];
      const [tileGeo, faceGeo] = tileGeos(TILE);
      const tx0 = cx - ((w.length - 1) * gap) / 2;
      for (let p = 0; p < w.length; p++) {
        // Empty slots are darker so the word's length reads clearly against any backdrop.
        const mat = new THREE.MeshStandardMaterial({ color: new THREE.Color(theme.tile).multiplyScalar(0.22), roughness: 0.45, metalness: 0.05 });
        const body = new THREE.Mesh(tileGeo, mat);
        body.position.set(tx0 + p * gap, y + TOP + TILE / 2 + 0.02, 0.2);
        body.castShadow = true;
        const face = new THREE.Mesh(faceGeo, new THREE.MeshBasicMaterial({ map: letterTexture(letters(i, p)), transparent: true, depthWrite: false }));
        face.position.z = 0.115; face.visible = false;
        body.add(face);
        this.group.add(body);
        tiles.push({ body, face, mat, state: 'empty', anim: 0 });
      }
      this.rungs.push({ plank, tiles, y, shake: 0, x0, x1 });
    });

    // Summit ledge
    this.summitY = rungY(n) + TOP;
    spans.push([-2.6, 2.6]);
    this.ledge(5.2, rungY(n), 0, n);

    // Ladders alternate sides and stand where two neighbouring ledges overlap.
    for (let k = 0; k <= n; k++) {
      const [a0, a1] = spans[k], [b0, b1] = spans[k + 1];
      const lo = Math.max(a0, b0), hi = Math.min(a1, b1);
      const x = k % 2 === 0 ? lo + 0.55 : hi - 0.55;
      this.ladderX.push(x);
      this.ladder(x, k === 0 ? 0 : rungY(k - 1) + TOP, rungY(k) + TOP + 0.75);
    }

    this.flag = new THREE.Group();
    const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.05, 0.05, 2.6, 8), new THREE.MeshStandardMaterial({ color: '#dddddd', metalness: 0.6, roughness: 0.3 }));
    pole.position.y = 1.3; this.flag.add(pole);
    const cloth = new THREE.Mesh(new THREE.PlaneGeometry(1.1, 0.7, 8, 2), new THREE.MeshStandardMaterial({ color: '#e63946', side: THREE.DoubleSide, roughness: 0.8 }));
    cloth.position.set(0.58, 2.2, 0); cloth.name = 'cloth'; this.flag.add(cloth);
    this.flag.position.set(1.8, this.summitY, -0.2); this.group.add(this.flag);
    const chest = new THREE.Group();
    const cbody = new THREE.Mesh(new RoundedBoxGeometry(0.9, 0.55, 0.6, 2, 0.05), new THREE.MeshStandardMaterial({ color: '#9a5b2b', roughness: 0.7 }));
    chest.add(cbody);
    const lid = new THREE.Mesh(new THREE.CylinderGeometry(0.3, 0.3, 0.9, 12, 1, false, 0, Math.PI), new THREE.MeshStandardMaterial({ color: '#b06a33' }));
    lid.rotation.z = Math.PI / 2; lid.position.y = 0.27; chest.add(lid);
    const band = new THREE.Mesh(new THREE.BoxGeometry(0.95, 0.08, 0.62), new THREE.MeshStandardMaterial({ color: '#ffcc33', metalness: 0.8, roughness: 0.3 }));
    chest.add(band);
    chest.position.set(-1.2, this.summitY + 0.28, -0.1); chest.castShadow = true; this.group.add(chest);
  }

  /** A floating ledge: rock/wood body, a cap layer and drips underneath. */
  private ledge(W: number, y: number, cx: number, i: number): THREE.Object3D {
    const st = this.st;
    const g = new THREE.Group();
    const body = new THREE.Mesh(new RoundedBoxGeometry(W, 0.42, DEPTH, 3, 0.1), st.body);
    body.position.y = -0.12; body.castShadow = true; body.receiveShadow = true; g.add(body);
    const cap = new THREE.Mesh(new RoundedBoxGeometry(W + 0.12, 0.14, DEPTH + 0.1, 2, 0.06), st.cap);
    cap.position.y = TOP - 0.07; cap.receiveShadow = true; g.add(cap);
    // drips / icicles / roots hanging under the front edge
    const count = Math.floor(W * 2.2);
    for (let k = 0; k < count; k++) {
      const len = st.dripLen * (0.4 + ((k * 7919 + i * 131) % 100) / 100);
      const d = new THREE.Mesh(new THREE.ConeGeometry(0.07 + len * 0.12, len, 6), st.drip);
      d.rotation.x = Math.PI;
      d.position.set(-W / 2 + 0.25 + (k + 0.5) * ((W - 0.5) / count), -0.33 - len / 2 + 0.02, DEPTH / 2 - 0.1);
      g.add(d);
    }
    // a little decoration at the end without a ladder
    const end = i % 2 === 0 ? 1 : -1;
    if (st.torch) {
      const post = new THREE.Mesh(new THREE.CylinderGeometry(0.04, 0.05, 0.6, 6), new THREE.MeshStandardMaterial({ color: '#3a2a20' }));
      post.position.set(end * (W / 2 - 0.25), TOP + 0.3, 0.1); g.add(post);
      const fire = new THREE.Sprite(new THREE.SpriteMaterial({ map: glowTexture('#ffb347'), color: '#ff8a2a', blending: THREE.AdditiveBlending, depthWrite: false, transparent: true }));
      fire.position.set(end * (W / 2 - 0.25), TOP + 0.68, 0.1); fire.scale.setScalar(0.45); g.add(fire);
      this.torches.push(fire);
    } else if (st.decor.length && i % 2 === 0) {
      const name = st.decor[i % st.decor.length];
      const prop = assets.props.get(name);
      if (prop) {
        const holder = new THREE.Group();
        for (const part of prop.parts) {
          const m = new THREE.Mesh(part.geometry, part.material); m.userData.asset = true;
          m.applyMatrix4(part.matrix); m.castShadow = true; holder.add(m);
        }
        holder.scale.setScalar(st.decorScale);
        holder.position.set(end * (W / 2 - 0.35), TOP, -0.2);
        g.add(holder);
      }
    }
    g.position.set(cx, y, 0);
    this.group.add(g);
    return g;
  }

  private ladder(x: number, y0: number, y1: number) {
    const g = new THREE.Group();
    const h = y1 - y0;
    for (const sx of [-0.3, 0.3]) {
      const rail = new THREE.Mesh(new THREE.BoxGeometry(0.09, h, 0.09), this.st.ladder);
      rail.position.set(sx, h / 2, 0); rail.castShadow = true; g.add(rail);
    }
    const n = Math.max(2, Math.floor(h / 0.34));
    for (let k = 1; k < n; k++) {
      const r = new THREE.Mesh(new THREE.CylinderGeometry(0.035, 0.035, 0.62, 6), this.st.ladder);
      r.rotation.z = Math.PI / 2; r.position.set(0, (k * h) / n, 0); r.castShadow = true; g.add(r);
    }
    g.position.set(x, y0, LADDER_Z);
    this.group.add(g);
  }

  /** Put a collectible joker letter halfway up ladder k. */
  addJoker(k: number, ch: string, shown: string) {
    if (k <= 0 || k >= this.ladderX.length) return;
    const g = new THREE.Group();
    const coin = new THREE.Mesh(new THREE.CylinderGeometry(0.3, 0.3, 0.08, 24), new THREE.MeshStandardMaterial({ color: '#ffd23f', metalness: 0.6, roughness: 0.3, emissive: '#ffae00', emissiveIntensity: 0.35 }));
    coin.rotation.x = Math.PI / 2; g.add(coin);
    const face = new THREE.Mesh(new THREE.CircleGeometry(0.24, 24), new THREE.MeshBasicMaterial({ map: letterTexture(shown), transparent: true }));
    face.position.z = 0.045; g.add(face);
    const halo = new THREE.Sprite(new THREE.SpriteMaterial({ map: glowTexture('#fff2a8'), transparent: true, opacity: 0.6, depthWrite: false, blending: THREE.AdditiveBlending }));
    halo.scale.setScalar(1.1); g.add(halo);
    const y0 = rungY(k - 1) + TOP, y1 = rungY(k) + TOP;
    g.position.set(this.ladderX[k], (y0 + y1) / 2 + 0.2, LADDER_Z + 0.5);
    this.group.add(g);
    this.jokers.set(k, { group: g, ch, taken: false, t: 0 });
  }

  hasJoker(k: number) { const j = this.jokers.get(k); return !!j && !j.taken; }

  /** Collect the joker on ladder k; returns its letter. */
  takeJoker(k: number): string | null {
    const j = this.jokers.get(k);
    if (!j || j.taken) return null;
    j.taken = true; j.t = 0;
    return j.ch;
  }

  /** Height of the walkable surface of a level (-1 = ground). */
  standY(level: number) { return level < 0 ? 0 : rungY(level) + TOP; }

  setActive(i: number) { this.active = i; }

  reveal(i: number, p: number, state: 'hint' | 'found') {
    const t = this.rungs[i]?.tiles[p];
    if (!t || t.state === 'found') return;
    t.state = state; t.anim = 1; t.face.visible = true;
    t.mat.color.set(state === 'found' ? this.theme.tileFound : '#fff6d6');
  }

  /** Fill a whole rung with a staggered pop. */
  solve(i: number) {
    const r = this.rungs[i];
    r.tiles.forEach((t, p) => setTimeout(() => {
      t.state = 'hint'; // allow override
      this.reveal(i, p, 'found');
    }, p * 70));
  }

  shake(i: number) { if (this.rungs[i]) this.rungs[i].shake = 1; }

  update(dt: number) {
    this.time += dt;
    this.rungs.forEach((r, i) => {
      const pulse = i === this.active ? 0.5 + 0.5 * Math.sin(this.time * 4) : 0;
      r.shake = Math.max(0, r.shake - dt * 2.5);
      const sx = Math.sin(this.time * 50) * r.shake * 0.12;
      r.tiles.forEach((t) => {
        t.anim = Math.max(0, t.anim - dt * 3);
        const s = 1 + Math.sin(t.anim * Math.PI) * 0.35;
        t.body.scale.setScalar(s);
        t.body.rotation.y = t.anim * Math.PI * 2 * (t.state === 'found' ? 1 : 0);
        if (t.state === 'empty') {
          t.mat.emissive.set('#ffffff');
          t.mat.emissiveIntensity = pulse * 0.35;
        } else {
          t.mat.emissive.set(t.state === 'found' ? '#ffae00' : '#ffe08a');
          t.mat.emissiveIntensity = 0.15 + t.anim * 0.8;
        }
        t.body.position.x += sx - (t.body.userData.sx ?? 0);
        t.body.userData.sx = sx;
      });
    });
    for (const j of this.jokers.values()) {
      if (!j.taken) {
        j.group.rotation.y = Math.sin(this.time * 2 + j.group.position.y) * 0.5;
        j.group.position.y += Math.sin(this.time * 3 + j.group.position.x) * 0.002;
      } else if (j.group.visible) {
        j.t += dt;
        j.group.position.y += dt * 3;
        j.group.scale.setScalar(Math.max(0.01, 1 - j.t * 1.6));
        if (j.t > 0.6) j.group.visible = false;
      }
    }
    for (const f of this.torches) f.scale.setScalar(0.42 + Math.sin(this.time * 17 + f.position.x * 5) * 0.04 + Math.random() * 0.03);
    const cloth = this.flag.getObjectByName('cloth') as THREE.Mesh;
    const pos = cloth.geometry.attributes.position as THREE.BufferAttribute;
    for (let k = 0; k < pos.count; k++) {
      const x = (pos.getX(k) + 0.55);
      pos.setZ(k, Math.sin(this.time * 6 + x * 5) * 0.08 * x);
    }
    pos.needsUpdate = true;
  }

  dispose() {
    const mats = new Set<THREE.Material>();
    this.group.traverse((o) => {
      const m = o as THREE.Mesh;
      if (o.userData.asset) return; // geometry and material belong to the asset cache
      if (m.geometry && !isShared(m.geometry)) m.geometry.dispose();
      const mat = m.material as THREE.Material | undefined;
      if (mat) mats.add(mat);
    });
    // letter textures are cached; materials of shared props belong to the asset cache
    for (const m of mats) m.dispose();
  }
}
