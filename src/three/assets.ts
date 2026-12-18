import * as THREE from 'three';
import { GLTFLoader, type GLTF } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { MeshoptDecoder } from 'three/examples/jsm/libs/meshopt_decoder.module.js';

// Loads the CC0 Quaternius models (see public/models/LICENSE.txt) once and
// exposes them as reusable parts for instancing.
const base = import.meta.env.BASE_URL ?? './';
const url = (f: string) => `${base}models/${f}`;

export interface PropPart { geometry: THREE.BufferGeometry; material: THREE.Material; matrix: THREE.Matrix4 }
export interface Prop { name: string; parts: PropPart[]; height: number; radius: number }

class Assets {
  climber!: GLTF;
  props = new Map<string, Prop>();
  rockTex!: THREE.Texture;
  rockDesertTex!: THREE.Texture;
  ready: Promise<void>;
  progress = 0;
  onProgress: (p: number) => void = () => {};

  constructor() { this.ready = this.load(); }

  private async load() {
    const manager = new THREE.LoadingManager();
    manager.onProgress = (_u, loaded, total) => { this.progress = loaded / total; this.onProgress(this.progress); };
    const loader = new GLTFLoader(manager).setMeshoptDecoder(MeshoptDecoder);
    const tl = new THREE.TextureLoader(manager);
    const [climber, nature, rock, desert] = await Promise.all([
      loader.loadAsync(url('climber.glb')),
      loader.loadAsync(url('nature.glb')),
      tl.loadAsync(url('rocks.webp')),
      tl.loadAsync(url('rocks_desert.webp')),
    ]);
    for (const t of [rock, desert]) { t.colorSpace = THREE.SRGBColorSpace; t.flipY = false; t.wrapS = t.wrapT = THREE.RepeatWrapping; }
    this.rockTex = rock; this.rockDesertTex = desert;
    this.climber = climber;
    for (const holder of nature.scene.children) {
      holder.updateMatrixWorld(true);
      const parts: PropPart[] = [];
      const box = new THREE.Box3();
      holder.traverse((o) => {
        const m = o as THREE.Mesh;
        if (!m.isMesh) return;
        const mats = Array.isArray(m.material) ? m.material : [m.material];
        for (const mat of mats) {
          const sm = mat as THREE.MeshStandardMaterial;
          if (sm.map) sm.map.anisotropy = 4;
          // Foliage cards: alpha-tested, double sided, soft back lighting.
          if (sm.alphaTest > 0 || sm.transparent) { sm.side = THREE.DoubleSide; sm.alphaTest = Math.max(sm.alphaTest, 0.4); sm.transparent = false; }
        }
        parts.push({ geometry: m.geometry, material: mats[0], matrix: m.matrixWorld.clone() });
        box.expandByObject(m);
      });
      const size = box.getSize(new THREE.Vector3());
      this.props.set(holder.name, { name: holder.name, parts, height: size.y, radius: Math.max(size.x, size.z) / 2 });
    }
  }

  prop(name: string): Prop {
    const p = this.props.get(name);
    if (!p) throw new Error(`missing prop ${name}`);
    return p;
  }
}

export const assets = new Assets();
