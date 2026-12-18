import * as THREE from 'three';
import { buildEnvironment, THEMES, type Env } from './environment';
import { Ladder3D, rungY, STAND_Z } from './ladder';
import { Climber } from './climber';
import { flakeTexture } from './textures';
import type { Category } from '../core/catalog';
import { EffectComposer } from 'three/examples/jsm/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/examples/jsm/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/examples/jsm/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/examples/jsm/postprocessing/OutputPass.js';

/** Where the climber waits while menus are open: beside the ladder, in the clearing. */
const MENU_X = -5.6, MENU_Z = 3.2;

const SKY_FRAG = `uniform vec3 top;
uniform vec3 horizon;
uniform vec3 sunDir;
uniform vec3 sunColor;
uniform vec3 cloudColor;
uniform float clouds;
uniform float time;
varying vec3 vP;
float h21(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vn(vec2 p){ vec2 i = floor(p), f = fract(p); f = f*f*(3.0-2.0*f);
  return mix(mix(h21(i), h21(i+vec2(1,0)), f.x), mix(h21(i+vec2(0,1)), h21(i+vec2(1,1)), f.x), f.y); }
float fbm(vec2 p){ float s = 0.0, a = 0.5; for (int i = 0; i < 5; i++){ s += a*vn(p); p *= 2.03; a *= 0.5; } return s; }
void main(){
  vec3 d = normalize(vP);
  float h = max(d.y, 0.0);
  vec3 col = mix(horizon, top, pow(h, 0.55));
  col = mix(col, horizon * 0.92, smoothstep(0.0, -0.25, d.y));
  float sd = max(dot(d, normalize(sunDir)), 0.0);
  col += sunColor * (pow(sd, 6.0) * 0.18 + pow(sd, 64.0) * 0.5) ;
  col += sunColor * smoothstep(0.9993, 0.9997, sd) * 2.0;
  if (d.y > 0.0 && clouds > 0.0) {
    vec2 uv = d.xz / (d.y + 0.12) * 1.3 + vec2(time * 0.006, time * 0.002);
    float n = fbm(uv);
    float c = smoothstep(1.0 - clouds, 1.0 - clouds + 0.35, n) * smoothstep(0.0, 0.18, d.y);
    vec3 cc = mix(cloudColor * 0.82, cloudColor, smoothstep(0.4, 0.9, n)) + sunColor * pow(sd, 8.0) * 0.25;
    col = mix(col, cc, c * 0.9);
  }
  gl_FragColor = vec4(col, 1.0);
  #include <tonemapping_fragment>
  #include <colorspace_fragment>
}`;

/** Owns the renderer, camera, world backdrop, ladder and climber. */
export class Stage {
  renderer: THREE.WebGLRenderer;
  scene = new THREE.Scene();
  camera = new THREE.PerspectiveCamera(40, 1, 0.1, 400);
  climber: Climber;
  ladder: Ladder3D | null = null;
  world = -1;
  private env: Env | null = null;
  private sky!: THREE.Mesh;
  private skyMat!: THREE.ShaderMaterial;
  private pmrem: THREE.PMREMGenerator;
  private envRT: THREE.WebGLRenderTarget | null = null;
  private composer: EffectComposer | null = null;
  private bloom: UnrealBloomPass | null = null;
  quality: 'high' | 'low';
  private sun = new THREE.DirectionalLight('#ffffff', 2);
  private hemi = new THREE.HemisphereLight('#ffffff', '#888888', 1);
  private particles: THREE.Points | null = null;
  private pVel: Float32Array = new Float32Array();
  private confetti: THREE.Points | null = null;
  private cVel: Float32Array = new Float32Array();
  private confettiT = 0;
  private camY = 3;
  private camTargetY = 3;
  private time = 0;
  private last = performance.now();
  /** fraction of screen height covered by the bottom UI panel */
  bottomInset = 0.4;
  topInset = 0.1;
  mode: 'menu' | 'game' | 'closeup' = 'menu';
  private menuAngle = 0;
  onFrame: ((dt: number) => void) | null = null;
  paused = false;
  freeCam = false;

  constructor(private canvas: HTMLCanvasElement, equip: Record<Category, string>, quality: 'high' | 'low' = 'high') {
    this.quality = quality;
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.0;
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFShadowMap;
    this.pmrem = new THREE.PMREMGenerator(this.renderer);

    this.sun.position.set(8, 20, 12);
    this.sun.castShadow = true;
    const sc = this.sun.shadow.camera;
    sc.left = -14; sc.right = 14; sc.top = 14; sc.bottom = -14; sc.near = 1; sc.far = 80;
    this.sun.shadow.bias = -0.0006; this.sun.shadow.normalBias = 0.02;
    this.scene.add(this.sun, this.sun.target, this.hemi);

    // sky dome: gradient, sun glow and drifting procedural clouds
    this.skyMat = new THREE.ShaderMaterial({
      side: THREE.BackSide, depthWrite: false, fog: false,
      uniforms: { top: { value: new THREE.Color() }, horizon: { value: new THREE.Color() }, sunDir: { value: new THREE.Vector3(0, 1, 0) }, sunColor: { value: new THREE.Color() }, cloudColor: { value: new THREE.Color() }, clouds: { value: 0 }, time: { value: 0 } },
      vertexShader: 'varying vec3 vP;\nvoid main(){ vP = position; vec4 p = projectionMatrix * modelViewMatrix * vec4(position, 1.0); gl_Position = p.xyww; }',
      fragmentShader: SKY_FRAG,
    });
    this.sky = new THREE.Mesh(new THREE.SphereGeometry(350, 48, 24), this.skyMat);
    this.sky.frustumCulled = false;
    this.sky.renderOrder = -1;
    this.scene.add(this.sky);

    this.climber = new Climber(equip);
    this.scene.add(this.climber.root);
    this.climber.setPosition(-1, 0, STAND_Z);

    window.addEventListener('resize', () => this.resize());
    this.setQuality(quality);
    this.renderer.setAnimationLoop(() => this.frame());
  }

  setWorld(world: number) {
    if (world === this.world) return;
    this.world = world;
    const th = THEMES[world];
    if (this.env) { this.scene.remove(this.env.group); this.env.dispose(); }
    this.env = buildEnvironment(world, (this.ladder?.summitY ?? 14));
    this.scene.add(this.env.group);
    const u = this.skyMat.uniforms;
    u.top.value.set(th.skyTop); u.horizon.value.set(th.skyBottom);
    u.sunDir.value.set(...th.sunDir).normalize(); u.sunColor.value.set(th.sun);
    u.cloudColor.value.set(th.cloudColor); u.clouds.value = th.clouds;
    this.scene.fog = new THREE.Fog(th.fog, th.fogNear, th.fogFar);
    this.sun.color.set(th.sun); this.sun.intensity = th.sunIntensity;
    this.hemi.color.set(th.hemiSky); this.hemi.groundColor.set(th.hemiGround); this.hemi.intensity = th.ambient;
    this.renderer.toneMappingExposure = th.exposure;
    // image based lighting captured from this world's sky
    const skyScene = new THREE.Scene();
    const skyCopy = new THREE.Mesh(this.sky.geometry, this.skyMat);
    skyScene.add(skyCopy);
    this.envRT?.dispose();
    this.envRT = this.pmrem.fromScene(skyScene, 0.02);
    this.scene.environment = this.envRT.texture;
    this.scene.environmentIntensity = th.envIntensity;
    this.buildParticles();
  }

  setQuality(q: 'high' | 'low') {
    this.quality = q;
    const high = q === 'high';
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio, high ? 2 : 1.5));
    this.sun.shadow.mapSize.set(high ? 2048 : 1024, high ? 2048 : 1024);
    this.sun.shadow.map?.dispose(); this.sun.shadow.map = null;
        this.composer?.dispose(); this.composer = null; this.bloom = null;
    if (high) {
      const size = this.renderer.getDrawingBufferSize(new THREE.Vector2());
      const rt = new THREE.WebGLRenderTarget(size.x, size.y, { type: THREE.HalfFloatType, samples: 4 });
      this.composer = new EffectComposer(this.renderer, rt);
      this.composer.addPass(new RenderPass(this.scene, this.camera));
      this.bloom = new UnrealBloomPass(new THREE.Vector2(size.x / 2, size.y / 2), 0.3, 0.5, 1.4);
      this.composer.addPass(this.bloom);
      this.composer.addPass(new OutputPass());
    }
    this.resize();
  }

  private buildParticles() {
    if (this.particles) { this.scene.remove(this.particles); this.particles.geometry.dispose(); }
    const p = THEMES[this.world].particles;
    const n = p.count;
    const pos = new Float32Array(n * 3);
    this.pVel = new Float32Array(n);
    for (let i = 0; i < n; i++) {
      pos[i * 3] = (Math.random() - 0.5) * 40;
      pos[i * 3 + 1] = Math.random() * 40;
      pos[i * 3 + 2] = -Math.random() * 30 + 8;
      this.pVel[i] = 0.5 + Math.random();
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
    const m = new THREE.PointsMaterial({ color: p.color, size: p.size, map: flakeTexture(), transparent: true, depthWrite: false, blending: p.rise ? THREE.AdditiveBlending : THREE.NormalBlending });
    this.particles = new THREE.Points(g, m);
    this.scene.add(this.particles);
  }

  loadLadder(words: string[], world: number, display: (w: string) => string = (w) => w.toUpperCase()) {
    if (this.ladder) { this.scene.remove(this.ladder.group); this.ladder.dispose(); }
    const shown = words.map((w) => [...display(w)]);
    this.ladder = new Ladder3D(words, THEMES[world], (i, p) => shown[i][p] ?? words[i][p], world);
    this.scene.add(this.ladder.group);
    this.setWorld(world);
    this.climber.idle();
    this.climber.setPosition(this.ladder.ladderX[0] + 1.3, 0, STAND_Z);
    this.camTargetY = this.camY = this.focusY(-1);
  }

  /** Camera aims slightly above the climber so upcoming rungs are visible. */
  focusY(rung: number) { return rungY(rung) + 2.6; }
  follow(rung: number) { this.camTargetY = this.focusY(rung); }
  followY(y: number) { this.camTargetY = y; }

  burstConfetti(y: number) {
    if (this.confetti) { this.scene.remove(this.confetti); this.confetti.geometry.dispose(); }
    const n = 220;
    const pos = new Float32Array(n * 3), col = new Float32Array(n * 3);
    this.cVel = new Float32Array(n * 3);
    const palette = ['#ff6b6b', '#ffd23f', '#4dabf7', '#69db7c', '#f783ac', '#ffffff'].map((c) => new THREE.Color(c));
    for (let i = 0; i < n; i++) {
      pos.set([0, y, 0.5], i * 3);
      const a = Math.random() * Math.PI * 2, sp = 3 + Math.random() * 6;
      this.cVel.set([Math.cos(a) * sp, 5 + Math.random() * 7, Math.sin(a) * sp * 0.4], i * 3);
      const c = palette[i % palette.length]; col.set([c.r, c.g, c.b], i * 3);
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
    g.setAttribute('color', new THREE.BufferAttribute(col, 3));
    this.confetti = new THREE.Points(g, new THREE.PointsMaterial({ size: 0.22, vertexColors: true, map: flakeTexture(), transparent: true, depthWrite: false }));
    this.confettiT = 3;
    this.scene.add(this.confetti);
  }

  resize() {
    const w = this.canvas.clientWidth || window.innerWidth, h = this.canvas.clientHeight || window.innerHeight;
    this.renderer.setSize(w, h, false);
    this.composer?.setPixelRatio(this.renderer.getPixelRatio());
    this.composer?.setSize(w, h);
    this.camera.aspect = w / h;
    // Shift the projection so the scene's centre sits in the visible gap between HUD and wheel.
    const shift = (this.bottomInset - this.topInset) / 2;
    if (this.mode === 'game') this.camera.setViewOffset(w, h, 0, h * shift, w, h);
    else this.camera.clearViewOffset();
    this.camera.updateProjectionMatrix();
  }

  setMode(mode: 'menu' | 'game' | 'closeup') {
    this.mode = mode;
    // Off the ladder the climber waits on the snow in front of it.
    if (mode !== 'game') { this.climber.idle(); this.climber.setPosition(MENU_X, 0, MENU_Z); }
    this.resize();
  }

  private frame() {
    const now = performance.now();
    const dt = Math.min(0.05, (now - this.last) / 1000);
    this.last = now;
    if (this.paused) { this.render(); return; }
    this.time += dt;
    this.onFrame?.(dt);
    this.climber.update(dt);
    this.ladder?.update(dt);
    this.env?.update(this.time, dt);

    // camera: fit ladder width (≈7.6 units) to the screen width
    const aspect = this.camera.aspect;
    const visibleH = this.mode === 'game' ? 1 - this.bottomInset - this.topInset : 1;
    const needW = 7.8;
    const fovR = THREE.MathUtils.degToRad(this.camera.fov);
    const distW = needW / (2 * Math.tan(fovR / 2) * aspect);
    const distH = 7.2 / (2 * Math.tan(fovR / 2) * visibleH);
    let dist = Math.max(distW, distH, 11);
    if (this.freeCam) {
      // camera driven externally (debug / screenshots)
    } else if (this.mode === 'menu') {
      // slow orbit around the climber standing beside the ladder, landscape behind
      this.menuAngle += dt * 0.12;
      const a = Math.sin(this.menuAngle) * 0.3 - 0.15;
      const cx = MENU_X, cz = MENU_Z;
      this.camera.position.set(cx + Math.sin(a) * 9.5, 1.9, cz + Math.cos(a) * 9.5);
      this.camera.lookAt(cx + Math.sin(a) * 1.2, 0.55, cz);
    } else if (this.mode === 'closeup') {
      this.menuAngle += dt * 0.5;
      const a = Math.sin(this.menuAngle) * 0.6;
      const cx = MENU_X;
      // look below the climber so they sit in the upper third, above the shop list
      this.camera.position.set(cx + Math.sin(a) * 7, 1.5, MENU_Z + Math.cos(a) * 7);
      this.camera.lookAt(cx, -0.55, MENU_Z);
    } else {
      this.camY += (this.camTargetY - this.camY) * Math.min(1, dt * 3);
      this.camera.position.set(1.0, this.camY + 0.8, dist);
      this.camera.lookAt(0.2, this.camY - 0.3, 0);
    }
    // keep sun/shadow centered on the action
    const fy = this.climber.root.position.y;
    this.sun.position.set(8, fy + 20, 14); this.sun.target.position.set(0, fy + 2, 0);

    // ambient particles follow the camera height
    if (this.particles) {
      const p = THEMES[this.world].particles;
      const arr = (this.particles.geometry.attributes.position as THREE.BufferAttribute).array as Float32Array;
      const cy = this.camera.position.y;
      for (let i = 0; i < this.pVel.length; i++) {
        const k = i * 3;
        arr[k + 1] += (p.rise ? 1 : -1) * p.speed * this.pVel[i] * dt;
        arr[k] += Math.sin(this.time * 0.7 + i) * p.drift * dt;
        if (arr[k + 1] < cy - 20) arr[k + 1] = cy + 20;
        if (arr[k + 1] > cy + 20) arr[k + 1] = cy - 20;
      }
      this.particles.geometry.attributes.position.needsUpdate = true;
    }
    if (this.confetti) {
      this.confettiT -= dt;
      const arr = (this.confetti.geometry.attributes.position as THREE.BufferAttribute).array as Float32Array;
      for (let i = 0; i < arr.length; i += 3) {
        this.cVel[i + 1] -= 9 * dt;
        this.cVel[i] *= 0.99;
        arr[i] += this.cVel[i] * dt; arr[i + 1] += this.cVel[i + 1] * dt; arr[i + 2] += this.cVel[i + 2] * dt;
      }
      this.confetti.geometry.attributes.position.needsUpdate = true;
      (this.confetti.material as THREE.PointsMaterial).opacity = Math.min(1, this.confettiT);
      if (this.confettiT <= 0) { this.scene.remove(this.confetti); this.confetti.geometry.dispose(); this.confetti = null; }
    }
    this.skyMat.uniforms.time.value = this.time;
    this.sky.position.copy(this.camera.position);
    this.render();
  }

  private render() {
    if (this.composer) this.composer.render();
    else this.renderer.render(this.scene, this.camera);
  }
}
