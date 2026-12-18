import * as THREE from 'three';
import { clone as cloneSkinned } from 'three/examples/jsm/utils/SkeletonUtils.js';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { item, type Category } from '../core/catalog';
import { assets } from './assets';

type State = 'idle' | 'climb' | 'react' | 'fallen' | 'celebrate';
/** One leg of a route: walk along a ledge, step to/from a ladder, or climb it. */
export interface PathPoint { x: number; y: number; z: number; mode: 'walk' | 'step' | 'climb'; onReach?: () => void }
const SPEED = { walk: 2.4, step: 1.6, climb: 1.7 };
const SCALE = 0.86; // mannequin is 1.75 m; the ladder is built for a ~1.5 unit climber

const mat = (color: string, o: Partial<THREE.MeshStandardMaterialParameters> = {}) =>
  new THREE.MeshStandardMaterial({ color, roughness: 0.7, ...o });

/**
 * The player's mountaineer: Quaternius' rigged mannequin (CC0) with
 * skeletal animation clips from the Universal Animation Library, dressed with
 * an outfit (material colours) and gear attached to bones.
 */
export class Climber {
  root = new THREE.Group();
  private turn = new THREE.Group();          // yaw: 0 faces camera, π faces the ladder
  private model!: THREE.Object3D;
  private mixer!: THREE.AnimationMixer;
  private actions = new Map<string, THREE.AnimationAction>();
  private current: THREE.AnimationAction | null = null;
  private state: State = 'idle';
  private yaw = 0;
  private targetYaw = 0;
  private lookTimer = 6;
  private path: PathPoint[] = [];
  private pathDone: null | (() => void) = null;
  private leg: PathPoint['mode'] | null = null;
  private baseY = 0;
  private dizzy = new THREE.Group();
  private clock = 0;
  private owned: { dispose(): void }[] = [];

  constructor(equip: Record<Category, string>) {
    this.root.add(this.turn);
    this.build(equip);
  }

  rebuild(equip: Record<Category, string>) {
    this.turn.clear();
    for (const o of this.owned) o.dispose();
    this.owned = [];
    this.actions.clear();
    this.current = null;
    this.build(equip);
    this.set('idle');
  }

  private build(equip: Record<Category, string>) {
    const outfit = item(equip.outfit), pack = item(equip.backpack), gear = item(equip.gear), skin = item(equip.skin);
    const yeti = skin.extra === 'yeti';
    const model = cloneSkinned(assets.climber.scene);
    this.model = model;
    // Dress the mannequin by painting each vertex by the bone that drives it:
    // skin on the head, a jacket on torso and arms, trousers, gloves and boots.
    const skinCol = new THREE.Color(yeti ? '#f4f7fa' : skin.color);
    const jacket = new THREE.Color(yeti ? '#eef3f7' : outfit.color);
    const pants = new THREE.Color(yeti ? '#e3eaf0' : outfit.color2 ?? '#2d3e57');
    const gloves = new THREE.Color(yeti ? '#cfdbe5' : '#2b2d36');
    const boots = new THREE.Color(yeti ? '#9fb3c4' : '#5b3a22');
    const sole = new THREE.Color('#2a211c');
    model.updateMatrixWorld(true);
    let faceZ = 0.1;
    const v = new THREE.Vector3();
    model.traverse((o) => {
      const m = o as THREE.SkinnedMesh;
      if (!m.isSkinnedMesh) return;
      m.castShadow = true; m.receiveShadow = true; m.frustumCulled = false;
      const joints = (m.material as THREE.Material).name === 'M_Joints';
      m.skeleton.update();
      const g = m.geometry.clone();
      this.owned.push(g);
      const pos = g.attributes.position as THREE.BufferAttribute, si = g.attributes.skinIndex as THREE.BufferAttribute, sw = g.attributes.skinWeight as THREE.BufferAttribute;
      const names = m.skeleton.bones.map((b) => b.name);
      const col = new Float32Array(pos.count * 3);
      const c = new THREE.Color();
      for (let i = 0; i < pos.count; i++) {
        let best = 0, bw = -1;
        for (let k = 0; k < 4; k++) { const w = sw.getComponent(i, k); if (w > bw) { bw = w; best = si.getComponent(i, k); } }
        const n = names[best] ?? '';
        // rest-pose position in metres (positions are quantized, so go through the skin)
        v.fromBufferAttribute(pos, i); m.applyBoneTransform(i, v);
        const y = v.y;
        if (n === 'Head' || (n === 'neck_01' && y > 1.52)) {
          c.copy(skinCol);
          if (n === 'Head' && Math.abs(v.x) < 0.03 && y > 1.6 && y < 1.7 && v.z > 0) { faceZ = Math.max(faceZ, v.z); }
        } else if (/hand|index|middle|ring|pinky|thumb/.test(n)) c.copy(gloves);
        else if (/foot|ball/.test(n) || (n.startsWith('calf') && y < 0.3)) c.copy(y < 0.05 ? sole : boots);
        else if (/thigh|calf/.test(n) || (n === 'pelvis' && y < 0.97)) c.copy(pants);
        else c.copy(jacket);
        if (joints) c.multiplyScalar(0.78);
        col.set([c.r, c.g, c.b], i * 3);
      }
      g.setAttribute('color', new THREE.BufferAttribute(col, 3));
      m.geometry = g;
      const mt = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: yeti ? 1 : 0.62, metalness: 0 });
      this.owned.push(mt);
      m.material = mt;
    });
    model.scale.setScalar(SCALE);
    this.turn.add(model);
    model.updateMatrixWorld(true);
    const bone = (n: string) => model.getObjectByName(n)!;
    const attach = (b: string, obj: THREE.Object3D) => { obj.traverse((o) => { if ((o as THREE.Mesh).isMesh) (o as THREE.Mesh).castShadow = true; }); model.add(obj); obj.updateMatrixWorld(true); bone(b).attach(obj); };
    // All accessory coordinates below are in the mannequin's rest pose (metres, facing +Z).
    const head = new THREE.Group();
    const dark = new THREE.MeshBasicMaterial({ color: '#1b1410' });
    const fz = faceZ;
    for (const x of [-0.032, 0.032]) {
      const eye = new THREE.Mesh(new THREE.SphereGeometry(0.017, 14, 10), dark); eye.position.set(x, 1.665, fz - 0.012); eye.scale.set(0.9, 1.25, 0.6); head.add(eye);
      const glint = new THREE.Mesh(new THREE.SphereGeometry(0.0045, 6, 6), new THREE.MeshBasicMaterial({ color: '#fff' })); glint.position.set(x + 0.005, 1.673, fz - 0.003); head.add(glint);
      const cheek = new THREE.Mesh(new THREE.SphereGeometry(0.014, 8, 8), new THREE.MeshBasicMaterial({ color: '#ff8f80', transparent: true, opacity: 0.45 })); cheek.position.set(x * 1.6, 1.635, fz - 0.02); cheek.scale.z = 0.3; head.add(cheek);
    }
    const smile = new THREE.Mesh(new THREE.TorusGeometry(0.018, 0.004, 6, 12, Math.PI), dark); smile.position.set(0, 1.63, fz - 0.008); smile.rotation.z = Math.PI; head.add(smile);
    if (skin.extra === 'beanie' || !skin.extra) {
      const hat = new THREE.Mesh(new THREE.SphereGeometry(0.118, 24, 12, 0, Math.PI * 2, 0, Math.PI / 2), mat(outfit.color, { roughness: 0.9 })); hat.position.set(0, 1.69, 0.005); hat.scale.set(1, 1.05, 1.08); head.add(hat);
      const cuff = new THREE.Mesh(new THREE.TorusGeometry(0.115, 0.022, 10, 28), mat('#f4f1ea', { roughness: 0.95 })); cuff.rotation.x = Math.PI / 2; cuff.position.set(0, 1.7, 0.005); cuff.scale.set(1, 1.08, 1); head.add(cuff);
      const pom = new THREE.Mesh(new THREE.IcosahedronGeometry(0.035, 2), mat('#f4f1ea', { roughness: 1, flatShading: true })); pom.position.set(0, 1.83, 0); head.add(pom);
    } else if (skin.extra === 'ranger') {
      const felt = mat('#7a5a32', { roughness: 0.95 });
      const brim = new THREE.Mesh(new THREE.CylinderGeometry(0.2, 0.2, 0.012, 32), felt); brim.position.set(0, 1.735, 0); head.add(brim);
      const crown = new THREE.Mesh(new THREE.CylinderGeometry(0.085, 0.11, 0.1, 24), felt); crown.position.set(0, 1.79, 0); head.add(crown);
      const band = new THREE.Mesh(new THREE.CylinderGeometry(0.111, 0.111, 0.02, 24), mat('#3f2b16')); band.position.set(0, 1.75, 0); head.add(band);
    } else if (skin.extra === 'explorer') {
      const pith = mat('#e8dcb5', { roughness: 0.8 });
      const dome = new THREE.Mesh(new THREE.SphereGeometry(0.13, 24, 12, 0, Math.PI * 2, 0, Math.PI / 2), pith); dome.position.set(0, 1.71, 0); dome.scale.set(1, 0.9, 1.1); head.add(dome);
      const brim = new THREE.Mesh(new THREE.CylinderGeometry(0.19, 0.19, 0.01, 32), pith); brim.position.set(0, 1.71, 0); head.add(brim);
    } else if (yeti) {
      const fur = mat('#f4f7fa', { roughness: 1, flatShading: true });
      const cap = new THREE.Mesh(new THREE.IcosahedronGeometry(0.125, 2), fur); cap.position.set(0, 1.7, -0.02); cap.scale.set(1, 0.9, 1); head.add(cap);
      for (const x of [-0.08, 0.08]) { const horn = new THREE.Mesh(new THREE.ConeGeometry(0.02, 0.09, 10), mat('#f2e6c9')); horn.position.set(x, 1.8, 0); horn.rotation.z = -x * 4; head.add(horn); }
    }
    // dizzy stars, shown after a fall
    this.dizzy = new THREE.Group();
    for (let i = 0; i < 4; i++) {
      const st = new THREE.Mesh(new THREE.OctahedronGeometry(0.03), new THREE.MeshBasicMaterial({ color: '#ffd23f' }));
      const a = (i / 4) * Math.PI * 2; st.position.set(Math.cos(a) * 0.16, 0, Math.sin(a) * 0.16); this.dizzy.add(st);
    }
    this.dizzy.position.set(0, 1.9, 0); this.dizzy.visible = false; head.add(this.dizzy);
    attach('Head', head);

    // scarf
    if (!yeti) {
      const scarfM = mat(outfit.color2 === '#c9a227' ? '#c9a227' : '#f4c430', { roughness: 0.95 });
      const scarf = new THREE.Group();
      const ring = new THREE.Mesh(new THREE.TorusGeometry(0.075, 0.03, 10, 24), scarfM); ring.rotation.x = Math.PI / 2 - 0.15; ring.position.set(0, 1.49, 0.0); scarf.add(ring);
      const tail = new THREE.Mesh(new RoundedBoxGeometry(0.06, 0.18, 0.025, 2, 0.01), scarfM); tail.position.set(0.04, 1.39, 0.085); tail.rotation.set(0.15, 0, 0.18); scarf.add(tail);
      attach('neck_01', scarf);
    }

    // backpack with sleeping roll and the chosen gear
    const packM = mat(pack.color, { roughness: 0.85 }), packM2 = mat(pack.color2 ?? '#444', { roughness: 0.85 });
    const big = pack.extra === 'big';
    const bp = new THREE.Group();
    const bag = new THREE.Mesh(new RoundedBoxGeometry(0.3, big ? 0.46 : 0.38, 0.17, 3, 0.05), packM); bag.position.set(0, 1.25, -0.2); bp.add(bag);
    const pocket = new THREE.Mesh(new RoundedBoxGeometry(0.22, 0.14, 0.06, 2, 0.02), packM2); pocket.position.set(0, 1.16, -0.295); bp.add(pocket);
    const flap = new THREE.Mesh(new RoundedBoxGeometry(0.31, 0.08, 0.18, 2, 0.03), packM2); flap.position.set(0, big ? 1.46 : 1.42, -0.2); bp.add(flap);
    const roll = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.06, 0.36, 16), mat('#3c6e71', { roughness: 0.9 })); roll.rotation.z = Math.PI / 2; roll.position.set(0, big ? 1.53 : 1.49, -0.2); bp.add(roll);
    for (const x of [-0.09, 0.09]) { const strap = new THREE.Mesh(new THREE.BoxGeometry(0.035, 0.34, 0.012), packM2); strap.position.set(x, 1.29, 0.105); strap.rotation.x = -0.12; bp.add(strap); }
    if (gear.extra === 'axe') {
      const shaft = new THREE.Mesh(new THREE.CylinderGeometry(0.012, 0.012, 0.5, 8), mat('#6b4a2b')); shaft.position.set(0.17, 1.3, -0.24); shaft.rotation.z = 0.25; bp.add(shaft);
      const blade = new THREE.Mesh(new RoundedBoxGeometry(0.2, 0.03, 0.02, 1, 0.008), mat(gear.color, { metalness: 0.9, roughness: 0.25 })); blade.position.set(0.23, 1.54, -0.24); blade.rotation.z = 0.25; bp.add(blade);
    } else if (gear.extra === 'rope') {
      const rope = new THREE.Mesh(new THREE.TorusGeometry(0.1, 0.025, 10, 28), mat(gear.color, { roughness: 1 })); rope.position.set(0, 1.22, -0.3); bp.add(rope);
    } else if (gear.extra === 'lantern') {
      const lantern = new THREE.Group();
      const glass = new THREE.Mesh(new THREE.SphereGeometry(0.045, 12, 10), new THREE.MeshStandardMaterial({ color: gear.color, emissive: gear.color, emissiveIntensity: 3 })); lantern.add(glass);
      const cap = new THREE.Mesh(new THREE.CylinderGeometry(0.05, 0.05, 0.02, 10), mat('#333', { metalness: 0.7 })); cap.position.y = 0.05; lantern.add(cap);
      lantern.add(new THREE.PointLight(gear.color, 1.5, 3, 2));
      lantern.position.set(0.18, 1.12, -0.24); bp.add(lantern);
    } else if (gear.extra === 'flag') {
      const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.01, 0.01, 0.75, 6), mat('#ddd', { metalness: 0.6 })); pole.position.set(0.12, 1.6, -0.25); bp.add(pole);
      const f = new THREE.Mesh(new THREE.PlaneGeometry(0.24, 0.15), mat(gear.color, { side: THREE.DoubleSide })); f.position.set(0.24, 1.9, -0.25); bp.add(f);
    }
    attach('spine_03', bp);

    // animation
    this.mixer = new THREE.AnimationMixer(model);
    for (const clip of assets.climber.animations) {
      const a = this.mixer.clipAction(clip);
      this.actions.set(clip.name, a);
    }
    this.mixer.addEventListener('finished', (e) => this.onFinished((e as unknown as { action: THREE.AnimationAction }).action));
    this.play('Idle_Loop', 0);
  }

  private play(name: string, fade = 0.25, once = false, timeScale = 1) {
    const next = this.actions.get(name);
    if (!next) return;
    next.reset();
    next.setLoop(once ? THREE.LoopOnce : THREE.LoopRepeat, Infinity);
    next.clampWhenFinished = once;
    next.timeScale = timeScale;
    next.enabled = true;
    next.setEffectiveWeight(1);
    if (this.current && this.current !== next) next.crossFadeFrom(this.current, fade, false);
    next.play();
    this.current = next;
  }

  private onFinished(a: THREE.AnimationAction) {
    if (a !== this.current) return;
    const name = a.getClip().name;
    if (this.state === 'fallen') return;
    if (this.state === 'celebrate' && name === 'BackFlip') { this.play('Dance_Loop', 0.3); return; }
    if (this.state === 'react' || this.state === 'idle') this.set('idle');
  }

  get busy() { return this.state === 'climb'; }

  setPosition(x: number, y: number, z: number) { this.root.position.set(x, y, z); this.baseY = y; this.yaw = this.targetYaw = 0; }

  /** Follow a route of walk/step/climb legs, then cheer and call `done`. */
  travel(path: PathPoint[], done?: () => void) {
    this.path = path.slice();
    this.pathDone = done ?? null;
    this.state = 'climb';
    this.leg = null;
    this.dizzy.visible = false;
  }

  cheer() { this.state = 'react'; this.targetYaw = 0; this.play('Celebration', 0.2, true, 1.35); }
  sad() { if (this.state === 'climb') return; this.state = 'react'; this.play('Crying', 0.2, true, 1.6); }
  slip() { if (this.state === 'climb') return; this.state = 'react'; this.play('Hit_Head', 0.12, true, 1.1); }
  fall() { this.state = 'fallen'; this.targetYaw = 0; this.play('Death01', 0.15, true); setTimeout(() => { if (this.state === 'fallen') this.dizzy.visible = true; }, 900); }
  revive() { this.state = 'react'; this.dizzy.visible = false; this.play('Jump_Land', 0.3, true); }
  celebrate() { this.state = 'celebrate'; this.targetYaw = 0; this.play('BackFlip', 0.2, true); }
  idle() { this.set('idle'); }

  private set(s: State) {
    this.state = s;
    this.dizzy.visible = false;
    if (s === 'idle') { this.targetYaw = 0; this.play('Idle_Loop', 0.35); this.lookTimer = 5 + Math.random() * 4; }
  }

  update(dt: number) {
    this.clock += dt;
    if (this.state === 'climb') {
      const p = this.path[0];
      if (!p) {
        this.state = 'react';
        this.baseY = this.root.position.y;
        const cb = this.pathDone; this.pathDone = null;
        this.cheer();
        cb?.();
      } else {
        if (this.leg !== p.mode) {
          this.leg = p.mode;
          if (p.mode === 'climb') this.play('Climb_Up_Loop', 0.15, false, 1.3);
          else this.play('Walk_Loop', 0.2, false, p.mode === 'step' ? 0.9 : 1.15);
        }
        const pos = this.root.position;
        const dx = p.x - pos.x, dy = p.y - pos.y, dz = p.z - pos.z;
        const dist = Math.hypot(dx, dy, dz);
        const stepLen = SPEED[p.mode] * dt;
        if (p.mode === 'climb') this.targetYaw = Math.PI;
        else if (p.mode === 'walk' && Math.abs(dx) > 0.05) this.targetYaw = dx > 0 ? Math.PI / 2 : -Math.PI / 2;
        else if (p.mode === 'step') this.targetYaw = Math.PI;
        if (dist <= stepLen) {
          pos.set(p.x, p.y, p.z);
          this.path.shift();
          p.onReach?.();
        } else pos.set(pos.x + (dx / dist) * stepLen, pos.y + (dy / dist) * stepLen, pos.z + (dz / dist) * stepLen);
      }
    } else {
      this.root.position.y += (this.baseY - this.root.position.y) * Math.min(1, dt * 10);
      if (this.state === 'idle') {
        this.lookTimer -= dt;
        if (this.lookTimer <= 0) { this.state = 'react'; this.play('Idle_LookAround_Loop', 0.4, true); this.lookTimer = 7; }
      }
    }
    // smooth turning between facing the camera and the ladder
    this.yaw += (this.targetYaw - this.yaw) * Math.min(1, dt * 9);
    this.turn.rotation.y = this.yaw;
    this.dizzy.rotation.y = this.clock * 4;
    this.mixer.update(dt);
  }
}
