import * as THREE from 'three';
import { buildEnvironment, THEMES, type Env } from './environment';
import { Ladder3D, CLIMBER_X, rungY } from './ladder';
import { Climber } from './climber';
import { flakeTexture } from './textures';
import type { Category } from '../core/catalog';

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

  constructor(private canvas: HTMLCanvasElement, equip: Record<Category, string>) {
    const lowEnd = (navigator.hardwareConcurrency ?? 4) <= 4 || /Mobi|Android/i.test(navigator.userAgent);
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: !lowEnd, powerPreference: 'high-performance' });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio, lowEnd ? 1.75 : 2));
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.0;
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFShadowMap;

    this.sun.position.set(8, 20, 12);
    this.sun.castShadow = true;
    this.sun.shadow.mapSize.set(lowEnd ? 1024 : 2048, lowEnd ? 1024 : 2048);
    const sc = this.sun.shadow.camera;
    sc.left = -9; sc.right = 9; sc.top = 9; sc.bottom = -9; sc.near = 1; sc.far = 60;
    this.sun.shadow.bias = -0.0006; this.sun.shadow.normalBias = 0.02;
    this.scene.add(this.sun, this.sun.target, this.hemi);

    // gradient sky dome
    this.sky = new THREE.Mesh(
      new THREE.SphereGeometry(300, 32, 16),
      new THREE.ShaderMaterial({
        side: THREE.BackSide, depthWrite: false, fog: false,
        uniforms: { top: { value: new THREE.Color() }, bottom: { value: new THREE.Color() } },
        vertexShader: 'varying vec3 vP; void main(){ vP = normalize(position); gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.0); }',
        fragmentShader: 'uniform vec3 top;\nuniform vec3 bottom;\nvarying vec3 vP;\nvoid main(){\n  float h = clamp(vP.y*1.6+0.15,0.0,1.0);\n  gl_FragColor = vec4(mix(bottom, top, pow(h,0.8)),1.0);\n  #include <colorspace_fragment>\n}',
      }),
    );
    this.scene.add(this.sky);

    this.climber = new Climber(equip);
    this.scene.add(this.climber.root);
    this.climber.setPosition(CLIMBER_X, 0, 0.1);

    window.addEventListener('resize', () => this.resize());
    this.resize();
    this.renderer.setAnimationLoop(() => this.frame());
  }

  setWorld(world: number) {
    if (world === this.world) return;
    this.world = world;
    const th = THEMES[world];
    if (this.env) { this.scene.remove(this.env.group); this.env.dispose(); }
    this.env = buildEnvironment(world, (this.ladder?.summitY ?? 14));
    this.scene.add(this.env.group);
    (this.sky.material as THREE.ShaderMaterial).uniforms.top.value.set(th.skyTop);
    (this.sky.material as THREE.ShaderMaterial).uniforms.bottom.value.set(th.skyBottom);
    this.scene.fog = new THREE.Fog(th.fog, th.fogNear, th.fogFar);
    this.sun.color.set(th.sun); this.sun.intensity = th.sunIntensity;
    this.hemi.color.set(th.hemiSky); this.hemi.groundColor.set(th.hemiGround); this.hemi.intensity = th.ambient;
    this.buildParticles();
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
    this.ladder = new Ladder3D(words, THEMES[world], (i, p) => shown[i][p] ?? words[i][p]);
    this.scene.add(this.ladder.group);
    this.setWorld(world);
    this.climber.idle();
    this.climber.setPosition(CLIMBER_X, 0, 0.1);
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
    if (mode !== 'game') { this.climber.idle(); this.climber.setPosition(CLIMBER_X + 1.2, 0, 2.2); }
    this.resize();
  }

  private frame() {
    const now = performance.now();
    const dt = Math.min(0.05, (now - this.last) / 1000);
    this.last = now;
    if (this.paused) { this.renderer.render(this.scene, this.camera); return; }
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
    if (this.mode === 'menu') {
      // slow orbit in front of the ladder base, climber framed between logo and buttons
      this.menuAngle += dt * 0.12;
      const a = Math.sin(this.menuAngle) * 0.35;
      const cx = CLIMBER_X + 1.2;
      this.camera.position.set(cx + Math.sin(a) * 11, 1.7, 2.2 + Math.cos(a) * 11);
      this.camera.lookAt(cx + Math.sin(a) * 1.5, 0.75, 2.2);
    } else if (this.mode === 'closeup') {
      this.menuAngle += dt * 0.5;
      const a = Math.sin(this.menuAngle) * 0.6;
      const cx = CLIMBER_X + 1.2;
      // look below the climber so they sit in the upper third, above the shop list
      this.camera.position.set(cx + Math.sin(a) * 8, 1.4, 2.2 + Math.cos(a) * 8);
      this.camera.lookAt(cx, -0.85, 2.2);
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
    this.renderer.render(this.scene, this.camera);
  }
}
