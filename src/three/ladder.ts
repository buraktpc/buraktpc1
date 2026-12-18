import * as THREE from 'three';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { letterTexture, stoneTexture, woodTexture } from './textures';
import type { Theme } from './environment';

export const RUNG_GAP = 1.75;
export const FIRST_RUNG = 1.5;
export const CLIMBER_X = -2.4;
export const rungY = (i: number) => (i < 0 ? 0 : FIRST_RUNG + i * RUNG_GAP);
const TILES_CX = 0.65, TILES_SPAN = 4.6;

interface Tile { body: THREE.Mesh; face: THREE.Mesh; mat: THREE.MeshStandardMaterial; state: 'empty' | 'hint' | 'found'; anim: number }
interface Rung { plank: THREE.Mesh; tiles: Tile[]; y: number; shake: number }

// Tiles grow for short words and shrink to fit long ones.
const geoCache = new Map<number, [THREE.BufferGeometry, THREE.BufferGeometry]>();
function tileGeos(size: number) {
  const k = Math.round(size * 100);
  if (!geoCache.has(k)) geoCache.set(k, [new RoundedBoxGeometry(size, size, 0.2, 3, 0.08), new THREE.PlaneGeometry(size * 0.92, size * 0.92)]);
  return geoCache.get(k)!;
}
const isShared = (g: THREE.BufferGeometry) => [...geoCache.values()].some(([a, b]) => a === g || b === g);

/** The word ladder: rails, one plank per word, letter tiles, and a summit at the top. */
export class Ladder3D {
  group = new THREE.Group();
  rungs: Rung[] = [];
  summitY = 0;
  flag!: THREE.Group;
  private active = -1;
  private time = 0;

  constructor(words: string[], private theme: Theme, letters: (i: number, p: number) => string) {
    const kind = theme.ladder;
    const map = kind === 'wood' ? woodTexture() : kind === 'stone' ? stoneTexture('#c9a77a', '#8f6f48') : kind === 'basalt' ? stoneTexture('#4b3a38', '#2a1d1c') : woodTexture('#f4efe6', '#c8b8f0');
    const railMat = new THREE.MeshStandardMaterial({ map, color: kind === 'crystal' ? '#ffffff' : '#ffffff', roughness: 0.8 });
    const plankMat = new THREE.MeshStandardMaterial({ map: map.clone(), roughness: 0.75 });
    plankMat.map!.repeat.set(2, 1); plankMat.map!.needsUpdate = true;
    if (kind === 'crystal') { railMat.emissive = new THREE.Color('#b9a8ff'); railMat.emissiveIntensity = 0.25; }

    const n = words.length;
    this.summitY = rungY(n) + 0.2;
    const railH = this.summitY + 0.4;
    for (const x of [-3.25, 3.25]) {
      const rail = new THREE.Mesh(new THREE.BoxGeometry(0.3, railH, 0.32), railMat);
      rail.position.set(x, railH / 2, -0.05); rail.castShadow = true; rail.receiveShadow = true;
      this.group.add(rail);
      // rope lashing decorations
      for (let i = 0; i < n; i++) {
        const lash = new THREE.Mesh(new THREE.TorusGeometry(0.2, 0.05, 6, 12), new THREE.MeshStandardMaterial({ color: '#d8c49a', roughness: 1 }));
        lash.rotation.x = Math.PI / 2; lash.position.set(x, rungY(i) + 0.02, -0.05); this.group.add(lash);
      }
    }

    words.forEach((w, i) => {
      const y = rungY(i);
      const plank = new THREE.Mesh(new RoundedBoxGeometry(6.4, 0.26, 1.0, 2, 0.06), plankMat);
      plank.position.set(0, y, 0); plank.castShadow = true; plank.receiveShadow = true;
      this.group.add(plank);
      const tiles: Tile[] = [];
      const gap = Math.min(0.78, TILES_SPAN / w.length);
      const TILE = gap * 0.9;
      const [tileGeo, faceGeo] = tileGeos(TILE);
      const x0 = TILES_CX - ((w.length - 1) * gap) / 2;
      for (let p = 0; p < w.length; p++) {
        // Empty slots are darker so the word's length reads clearly against any backdrop.
        const mat = new THREE.MeshStandardMaterial({ color: new THREE.Color(theme.tile).multiplyScalar(0.22), roughness: 0.45, metalness: 0.05 });
        const body = new THREE.Mesh(tileGeo, mat);
        body.position.set(x0 + p * gap, y + 0.13 + TILE / 2, 0.22);
        body.castShadow = true;
        const face = new THREE.Mesh(faceGeo, new THREE.MeshBasicMaterial({ map: letterTexture(letters(i, p)), transparent: true, depthWrite: false }));
        face.position.z = 0.105; face.visible = false;
        body.add(face);
        this.group.add(body);
        tiles.push({ body, face, mat, state: 'empty', anim: 0 });
      }
      this.rungs.push({ plank, tiles, y, shake: 0 });
    });

    // Summit platform with flag and treasure chest
    const top = new THREE.Mesh(new RoundedBoxGeometry(7.2, 0.4, 2.2, 2, 0.1), plankMat);
    top.position.set(0, this.summitY, -0.3); top.castShadow = true; top.receiveShadow = true; this.group.add(top);
    this.flag = new THREE.Group();
    const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.05, 0.05, 2.6, 8), new THREE.MeshStandardMaterial({ color: '#dddddd', metalness: 0.6, roughness: 0.3 }));
    pole.position.y = 1.3; this.flag.add(pole);
    const cloth = new THREE.Mesh(new THREE.PlaneGeometry(1.1, 0.7, 8, 2), new THREE.MeshStandardMaterial({ color: '#e63946', side: THREE.DoubleSide, roughness: 0.8 }));
    cloth.position.set(0.58, 2.2, 0); cloth.name = 'cloth'; this.flag.add(cloth);
    this.flag.position.set(2.4, this.summitY + 0.2, -0.4); this.group.add(this.flag);
    const chest = new THREE.Group();
    const cbody = new THREE.Mesh(new RoundedBoxGeometry(0.9, 0.55, 0.6, 2, 0.05), new THREE.MeshStandardMaterial({ color: '#9a5b2b', roughness: 0.7 }));
    chest.add(cbody);
    const lid = new THREE.Mesh(new THREE.CylinderGeometry(0.3, 0.3, 0.9, 12, 1, false, 0, Math.PI), new THREE.MeshStandardMaterial({ color: '#b06a33' }));
    lid.rotation.z = Math.PI / 2; lid.position.y = 0.27; chest.add(lid);
    const band = new THREE.Mesh(new THREE.BoxGeometry(0.95, 0.08, 0.62), new THREE.MeshStandardMaterial({ color: '#ffcc33', metalness: 0.8, roughness: 0.3 }));
    chest.add(band);
    chest.position.set(0.6, this.summitY + 0.48, -0.6); this.group.add(chest);
  }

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
    const cloth = this.flag.getObjectByName('cloth') as THREE.Mesh;
    const pos = cloth.geometry.attributes.position as THREE.BufferAttribute;
    for (let k = 0; k < pos.count; k++) {
      const x = (pos.getX(k) + 0.55);
      pos.setZ(k, Math.sin(this.time * 6 + x * 5) * 0.08 * x);
    }
    pos.needsUpdate = true;
  }

  dispose() {
    this.group.traverse((o) => {
      const m = o as THREE.Mesh;
      if (m.geometry && !isShared(m.geometry)) m.geometry.dispose();
      const mat = m.material as THREE.Material | undefined;
      if (mat && !(mat as THREE.MeshBasicMaterial).map?.userData?.shared) mat.dispose();
    });
  }
}
