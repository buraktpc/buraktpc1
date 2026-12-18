import * as THREE from 'three';
import { item } from '../core/catalog';
import type { Category } from '../core/catalog';

type State = 'idle' | 'look' | 'climb' | 'cheer' | 'sad' | 'slip' | 'fallen' | 'celebrate';

const mat = (color: string, o: Partial<THREE.MeshStandardMaterialParameters> = {}) =>
  new THREE.MeshStandardMaterial({ color, roughness: 0.75, ...o });
const capsule = (r: number, len: number, m: THREE.Material) => { const x = new THREE.Mesh(new THREE.CapsuleGeometry(r, len, 6, 12), m); x.castShadow = true; return x; };
const sphere = (r: number, m: THREE.Material, seg = 16) => { const x = new THREE.Mesh(new THREE.SphereGeometry(r, seg, seg), m); x.castShadow = true; return x; };

/**
 * Procedurally modelled and animated mountaineer. All poses are driven in
 * code (no skeleton files), so outfits can be recoloured instantly.
 */
export class Climber {
  root = new THREE.Group();
  private body = new THREE.Group();
  private torso = new THREE.Group();
  private head = new THREE.Group();
  private armL = new THREE.Group();
  private armR = new THREE.Group();
  private legL = new THREE.Group();
  private legR = new THREE.Group();
  private mouth!: THREE.Mesh;
  private brows: THREE.Mesh[] = [];
  private dizzy = new THREE.Group();
  private accessories = new THREE.Group();
  private state: State = 'idle';
  private t = 0;          // time in state
  private clock = 0;
  private nextLook = 4;
  private climb = { from: 0, to: 0, dur: 1, done: null as null | (() => void) };
  private baseY = 0;

  constructor(equip: Record<Category, string>) {
    this.root.add(this.body);
    this.build(equip);
  }

  rebuild(equip: Record<Category, string>) {
    this.body.clear();
    this.torso = new THREE.Group(); this.head = new THREE.Group();
    this.armL = new THREE.Group(); this.armR = new THREE.Group();
    this.legL = new THREE.Group(); this.legR = new THREE.Group();
    this.brows = []; this.accessories = new THREE.Group(); this.dizzy = new THREE.Group();
    this.build(equip);
  }

  private build(equip: Record<Category, string>) {
    const outfit = item(equip.outfit), pack = item(equip.backpack), gear = item(equip.gear), skin = item(equip.skin);
    const yeti = skin.extra === 'yeti';
    const jacket = mat(yeti ? '#f4f7fa' : outfit.color, { roughness: yeti ? 1 : 0.65 });
    const pants = mat(yeti ? '#e4ebf1' : outfit.color2 ?? '#2d3e57', { roughness: 0.85 });
    const skinM = mat(yeti ? '#a9c6dc' : skin.color, { roughness: 0.6 });
    const glove = mat(yeti ? '#dfe8ef' : '#2b2b2b');
    const boot = mat('#4a3020', { roughness: 0.9 });
    const dark = new THREE.MeshBasicMaterial({ color: '#1b1410' });
    const white = new THREE.MeshBasicMaterial({ color: '#ffffff' });

    // legs
    for (const [leg, x] of [[this.legL, -0.13], [this.legR, 0.13]] as const) {
      leg.position.set(x, 0.62, 0);
      const thigh = capsule(0.11, 0.36, pants); thigh.position.y = -0.26; leg.add(thigh);
      const b = new THREE.Mesh(new THREE.BoxGeometry(0.2, 0.16, 0.3), boot); b.position.set(0, -0.55, 0.05); b.castShadow = true; leg.add(b);
      const sole = new THREE.Mesh(new THREE.BoxGeometry(0.22, 0.04, 0.32), mat('#222')); sole.position.set(0, -0.63, 0.05); leg.add(sole);
      this.body.add(leg);
    }
    // torso
    this.torso.position.y = 0.62;
    const chest = capsule(0.27, 0.32, jacket); chest.position.y = 0.3; chest.scale.set(1, 1, 0.85); this.torso.add(chest);
    if (!yeti) {
      const zip = new THREE.Mesh(new THREE.BoxGeometry(0.025, 0.5, 0.02), mat('#d9d9d9', { metalness: 0.6 })); zip.position.set(0, 0.3, 0.235); this.torso.add(zip);
      const belt = new THREE.Mesh(new THREE.TorusGeometry(0.255, 0.035, 6, 20), mat('#3a3a3a')); belt.rotation.x = Math.PI / 2; belt.position.y = 0.08; belt.scale.z = 0.85; this.torso.add(belt);
      const scarf = new THREE.Mesh(new THREE.TorusGeometry(0.18, 0.07, 8, 16), mat(outfit.color2 === '#c9a227' ? '#c9a227' : '#f4d35e')); scarf.rotation.x = Math.PI / 2; scarf.position.y = 0.62; this.torso.add(scarf);
      const tail = new THREE.Mesh(new THREE.BoxGeometry(0.1, 0.25, 0.04), scarf.material); tail.position.set(0.1, 0.48, 0.2); tail.rotation.z = 0.2; this.torso.add(tail);
    } else {
      for (let i = 0; i < 10; i++) { const tuft = sphere(0.08, jacket, 6); tuft.position.set(Math.cos(i) * 0.24, 0.1 + (i % 5) * 0.12, Math.sin(i) * 0.2); this.torso.add(tuft); }
    }
    // backpack
    const packM = mat(pack.color, { roughness: 0.85 }), packM2 = mat(pack.color2 ?? '#444', { roughness: 0.85 });
    const big = pack.extra === 'big';
    const bag = new THREE.Mesh(new THREE.BoxGeometry(0.42, big ? 0.62 : 0.5, 0.24), packM); bag.position.set(0, 0.33, -0.3); bag.castShadow = true; this.torso.add(bag);
    const pocket = new THREE.Mesh(new THREE.BoxGeometry(0.3, 0.18, 0.06), packM2); pocket.position.set(0, 0.2, -0.43); this.torso.add(pocket);
    const roll = new THREE.Mesh(new THREE.CylinderGeometry(0.09, 0.09, 0.5, 12), packM2); roll.rotation.z = Math.PI / 2; roll.position.set(0, big ? 0.7 : 0.62, -0.3); this.torso.add(roll);
    for (const x of [-0.14, 0.14]) { const strap = new THREE.Mesh(new THREE.BoxGeometry(0.06, 0.5, 0.03), packM2); strap.position.set(x, 0.33, 0.225); strap.rotation.x = -0.1; this.torso.add(strap); }
    // gear on pack
    if (gear.extra === 'axe') {
      const shaft = new THREE.Mesh(new THREE.CylinderGeometry(0.025, 0.025, 0.7, 6), mat('#6b4a2b')); shaft.position.set(0.24, 0.4, -0.38); shaft.rotation.z = 0.3; this.torso.add(shaft);
      const headA = new THREE.Mesh(new THREE.BoxGeometry(0.3, 0.05, 0.04), mat(gear.color, { metalness: 0.8, roughness: 0.3 })); headA.position.set(0.34, 0.72, -0.38); headA.rotation.z = 0.3; this.torso.add(headA);
    } else if (gear.extra === 'rope') {
      const rope = new THREE.Mesh(new THREE.TorusGeometry(0.16, 0.045, 8, 20), mat(gear.color)); rope.position.set(0, 0.3, -0.45); this.torso.add(rope);
    } else if (gear.extra === 'lantern') {
      const lantern = new THREE.Group();
      const glass = sphere(0.08, new THREE.MeshStandardMaterial({ color: gear.color, emissive: gear.color, emissiveIntensity: 2 }), 10); lantern.add(glass);
      const cage = new THREE.Mesh(new THREE.CylinderGeometry(0.09, 0.09, 0.03, 8), mat('#333')); cage.position.y = 0.09; lantern.add(cage);
      const light = new THREE.PointLight(gear.color, 3, 4, 2); lantern.add(light);
      lantern.position.set(0.25, 0.15, -0.36); this.torso.add(lantern);
    } else if (gear.extra === 'flag') {
      const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.02, 0.02, 1.1, 6), mat('#ddd')); pole.position.set(0.18, 0.75, -0.4); this.torso.add(pole);
      const f = new THREE.Mesh(new THREE.PlaneGeometry(0.35, 0.22), mat(gear.color, { side: THREE.DoubleSide })); f.position.set(0.36, 1.18, -0.4); this.torso.add(f);
    }
    // arms
    for (const [arm, x] of [[this.armL, -0.36], [this.armR, 0.36]] as const) {
      arm.position.set(x, 0.55, 0);
      const up = capsule(0.085, 0.34, jacket); up.position.y = -0.22; arm.add(up);
      const g = sphere(0.1, glove, 10); g.position.y = -0.46; g.scale.set(1, 1.1, 0.9); arm.add(g);
      this.torso.add(arm);
    }
    // head
    this.head.position.y = 0.72;
    const face = sphere(0.27, skinM, 24); face.position.y = 0.22; face.scale.set(1, 0.98, 0.95); this.head.add(face);
    for (const x of [-0.095, 0.095]) {
      const eye = sphere(0.045, dark, 10); eye.position.set(x, 0.24, 0.235); eye.scale.z = 0.6; this.head.add(eye);
      const glint = sphere(0.015, white, 6); glint.position.set(x + 0.015, 0.26, 0.262); this.head.add(glint);
      const brow = new THREE.Mesh(new THREE.BoxGeometry(0.09, 0.02, 0.02), mat(yeti ? '#7f99ad' : '#4a2e1c')); brow.position.set(x, 0.32, 0.24); this.head.add(brow); this.brows.push(brow);
      const cheek = sphere(0.04, new THREE.MeshBasicMaterial({ color: '#ff9a8a', transparent: true, opacity: 0.55 }), 8); cheek.position.set(x * 1.6, 0.16, 0.22); cheek.scale.z = 0.3; this.head.add(cheek);
    }
    const nose = sphere(0.04, mat(yeti ? '#7f99ad' : '#e9a77f'), 10); nose.position.set(0, 0.19, 0.27); this.head.add(nose);
    this.mouth = new THREE.Mesh(new THREE.TorusGeometry(0.05, 0.012, 6, 12, Math.PI), dark);
    this.mouth.position.set(0, 0.1, 0.25); this.mouth.rotation.z = Math.PI; this.head.add(this.mouth);
    // hats
    if (skin.extra === 'beanie') {
      const hat = new THREE.Mesh(new THREE.SphereGeometry(0.285, 20, 12, 0, Math.PI * 2, 0, Math.PI / 2), mat(outfit.color)); hat.position.y = 0.27; hat.castShadow = true; this.head.add(hat);
      const cuff = new THREE.Mesh(new THREE.TorusGeometry(0.27, 0.05, 8, 20), mat('#f4f1ea')); cuff.rotation.x = Math.PI / 2; cuff.position.y = 0.29; this.head.add(cuff);
      const pom = sphere(0.08, mat('#f4f1ea'), 10); pom.position.y = 0.58; this.head.add(pom);
      const goggles = new THREE.Mesh(new THREE.TorusGeometry(0.06, 0.02, 6, 12), mat('#333')); goggles.position.set(0.09, 0.41, 0.2); goggles.rotation.x = -0.5; this.head.add(goggles);
      const g2 = goggles.clone(); g2.position.x = -0.09; this.head.add(g2);
    } else if (skin.extra === 'ranger') {
      const brim = new THREE.Mesh(new THREE.CylinderGeometry(0.45, 0.45, 0.03, 20), mat('#7a5a32')); brim.position.y = 0.4; this.head.add(brim);
      const crown = new THREE.Mesh(new THREE.CylinderGeometry(0.2, 0.25, 0.22, 16), mat('#7a5a32')); crown.position.y = 0.52; this.head.add(crown);
      const band = new THREE.Mesh(new THREE.CylinderGeometry(0.255, 0.255, 0.05, 16), mat('#3f2b16')); band.position.y = 0.44; this.head.add(band);
    } else if (skin.extra === 'explorer') {
      const helm = new THREE.Mesh(new THREE.SphereGeometry(0.31, 20, 10, 0, Math.PI * 2, 0, Math.PI / 2), mat('#e8dcb5')); helm.position.y = 0.3; this.head.add(helm);
      const brim = new THREE.Mesh(new THREE.CylinderGeometry(0.42, 0.42, 0.025, 20), mat('#e8dcb5')); brim.position.y = 0.31; this.head.add(brim);
    } else if (yeti) {
      for (const x of [-0.18, 0.18]) { const horn = new THREE.Mesh(new THREE.ConeGeometry(0.05, 0.2, 8), mat('#f2e6c9')); horn.position.set(x, 0.48, 0); horn.rotation.z = -x * 2; this.head.add(horn); }
      const fur = new THREE.Mesh(new THREE.SphereGeometry(0.3, 16, 10, 0, Math.PI * 2, 0, Math.PI / 2.2), jacket); fur.position.y = 0.25; fur.rotation.x = -0.35; this.head.add(fur);
    }
    // dizzy stars (shown when fallen)
    for (let i = 0; i < 3; i++) {
      const st = new THREE.Mesh(new THREE.OctahedronGeometry(0.06), new THREE.MeshBasicMaterial({ color: '#ffd23f' }));
      st.position.set(Math.cos((i / 3) * Math.PI * 2) * 0.3, 0, Math.sin((i / 3) * Math.PI * 2) * 0.3); this.dizzy.add(st);
    }
    this.dizzy.position.y = 0.65; this.dizzy.visible = false; this.head.add(this.dizzy);
    this.torso.add(this.head);
    this.body.add(this.torso);
    this.body.add(this.accessories);
    this.root.traverse((o) => { if ((o as THREE.Mesh).isMesh) (o as THREE.Mesh).castShadow = true; });
  }

  get busy() { return this.state === 'climb'; }

  setPosition(x: number, y: number, z: number) { this.root.position.set(x, y, z); this.baseY = y; }

  /** Climb vertically to `y`; `rungs` is how many rungs the climb spans. */
  climbTo(y: number, rungs: number, done?: () => void) {
    this.climb = { from: this.root.position.y, to: y, dur: 0.35 + Math.max(1, rungs) * 0.55, done: done ?? null };
    this.set('climb');
  }
  cheer() { this.set('cheer'); }
  sad() { if (this.state !== 'climb') this.set('sad'); }
  slip() { if (this.state !== 'climb') this.set('slip'); }
  fall() { this.set('fallen'); }
  revive() { this.set('cheer'); }
  celebrate() { this.set('celebrate'); }
  idle() { this.set('idle'); }

  private set(s: State) { this.state = s; this.t = 0; this.dizzy.visible = s === 'fallen'; }

  update(dt: number) {
    this.t += dt; this.clock += dt;
    const t = this.t, c = this.clock;
    // reset pose
    const P = { bodyY: 0, rotY: 0, torsoX: 0, torsoZ: 0, headY: 0, headX: 0, headZ: 0, armLX: 0, armLZ: 0.15, armRX: 0, armRZ: -0.15, legLX: 0, legRX: 0, mouth: 1, brow: 0, bodyRotX: 0 };
    const breathe = Math.sin(c * 2.2) * 0.012;

    switch (this.state) {
      case 'idle':
      case 'look': {
        P.bodyY = breathe; P.armLZ = 0.15 + breathe; P.armRZ = -0.15 - breathe;
        if (this.state === 'idle') {
          this.nextLook -= dt;
          if (this.nextLook <= 0) { this.set('look'); this.nextLook = 5 + Math.random() * 4; }
        } else {
          P.headY = Math.sin(t * 2.2) * 0.7 * Math.min(1, t, 2.8 - t);
          P.headX = -0.15 * Math.min(1, t);
          if (t > 2.8) this.set('idle');
        }
        break;
      }
      case 'climb': {
        const turn = 0.18;
        const total = this.climb.dur;
        if (t < turn) P.rotY = (t / turn) * Math.PI;
        else if (t < total - turn) {
          P.rotY = Math.PI;
          const k = (t - turn) / (total - 2 * turn);
          const e = k < 0.5 ? 2 * k * k : 1 - Math.pow(-2 * k + 2, 2) / 2;
          this.root.position.y = this.climb.from + (this.climb.to - this.climb.from) * e;
          const cyc = Math.sin(k * Math.PI * 2 * Math.max(2, (this.climb.to - this.climb.from) / 0.9));
          P.armLX = -2.6 + cyc * 0.6; P.armRX = -2.6 - cyc * 0.6;
          P.armLZ = 0.25; P.armRZ = -0.25;
          P.legLX = -0.6 - cyc * 0.6; P.legRX = -0.6 + cyc * 0.6;
          P.bodyY = Math.abs(cyc) * 0.05;
        } else if (t < total) {
          this.root.position.y = this.climb.to;
          P.rotY = Math.PI * (1 - (t - (total - turn)) / turn);
        } else {
          this.root.position.y = this.climb.to; this.baseY = this.climb.to;
          const cb = this.climb.done; this.climb.done = null;
          this.set('cheer');
          cb?.();
        }
        break;
      }
      case 'cheer': {
        const k = Math.min(1, t / 0.9);
        P.bodyY = Math.sin(k * Math.PI) * 0.35;
        P.armLX = -Math.PI + Math.sin(t * 16) * 0.2; P.armRX = -Math.PI - Math.sin(t * 16) * 0.2;
        P.armLZ = 0.4; P.armRZ = -0.4; P.legLX = -0.3 * Math.sin(k * Math.PI); P.legRX = P.legLX;
        P.mouth = 1.6; P.headX = -0.15;
        if (t > 0.9) this.set('idle');
        break;
      }
      case 'sad': {
        P.headY = Math.sin(t * 14) * 0.35 * (1 - t);
        P.headX = 0.2; P.torsoX = 0.12; P.mouth = -1; P.brow = 1;
        P.armLZ = 0.05; P.armRZ = -0.05;
        if (t > 1) this.set('idle');
        break;
      }
      case 'slip': {
        const k = t / 1.0;
        const drop = Math.sin(Math.min(1, k) * Math.PI) * 0.35;
        P.bodyY = -drop; P.armLX = -2.5 + Math.sin(t * 25) * 0.6; P.armRX = -2.2 - Math.sin(t * 25) * 0.6;
        P.armLZ = 0.9; P.armRZ = -0.9; P.legLX = Math.sin(t * 20) * 0.5; P.legRX = -P.legLX;
        P.mouth = -1.4; P.brow = 1; P.torsoZ = Math.sin(t * 12) * 0.15;
        if (t > 1) this.set('idle');
        break;
      }
      case 'fallen': {
        const k = Math.min(1, t / 0.5);
        P.bodyY = -0.42 * k; P.legLX = -1.4 * k; P.legRX = -1.3 * k; P.torsoX = -0.25 * k;
        P.armLZ = 0.9; P.armRZ = -0.9; P.mouth = -1; P.brow = 1;
        P.headZ = Math.sin(c * 3) * 0.15;
        this.dizzy.rotation.y = c * 4;
        break;
      }
      case 'celebrate': {
        const hop = Math.abs(Math.sin(t * 5));
        P.bodyY = hop * 0.3; P.rotY = Math.sin(t * 1.5) * 0.4;
        P.armLX = -Math.PI + Math.sin(t * 10) * 0.4; P.armRX = -Math.PI + Math.cos(t * 10) * 0.4;
        P.armLZ = 0.5; P.armRZ = -0.5; P.mouth = 1.8; P.legLX = -hop * 0.3; P.legRX = -hop * 0.3;
        break;
      }
    }
    if (this.state !== 'climb') this.root.position.y += (this.baseY - this.root.position.y) * Math.min(1, dt * 10);

    const L = (cur: number, to: number) => cur + (to - cur) * Math.min(1, dt * 14);
    this.body.position.y = L(this.body.position.y, P.bodyY);
    this.body.rotation.y = this.state === 'climb' ? P.rotY : L(this.body.rotation.y, P.rotY);
    this.torso.rotation.x = L(this.torso.rotation.x, P.torsoX);
    this.torso.rotation.z = L(this.torso.rotation.z, P.torsoZ);
    this.head.rotation.y = L(this.head.rotation.y, P.headY);
    this.head.rotation.x = L(this.head.rotation.x, P.headX);
    this.head.rotation.z = L(this.head.rotation.z, P.headZ);
    this.armL.rotation.x = L(this.armL.rotation.x, P.armLX); this.armL.rotation.z = L(this.armL.rotation.z, P.armLZ);
    this.armR.rotation.x = L(this.armR.rotation.x, P.armRX); this.armR.rotation.z = L(this.armR.rotation.z, P.armRZ);
    this.legL.rotation.x = L(this.legL.rotation.x, P.legLX); this.legR.rotation.x = L(this.legR.rotation.x, P.legRX);
    // face
    this.mouth.rotation.z = P.mouth > 0 ? Math.PI : 0;
    this.mouth.position.y = P.mouth > 0 ? 0.11 : 0.06;
    this.mouth.scale.set(Math.abs(P.mouth), Math.abs(P.mouth), 1);
    this.brows.forEach((b, i) => { b.rotation.z = (i ? -1 : 1) * P.brow * 0.35; });
  }
}
