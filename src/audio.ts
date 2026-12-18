// Procedural audio: every sound and the ambient music are synthesised with
// WebAudio, so the game ships with no audio files and works offline.
type Sfx = 'select' | 'word' | 'step' | 'climb' | 'coin' | 'complete' | 'wrong' | 'click' | 'bonus' | 'shuffle' | 'slip' | 'hint';

const SCALES = [
  [0, 2, 4, 7, 9],      // snow – major pentatonic
  [0, 2, 4, 7, 9, 11],  // forest
  [0, 1, 4, 5, 7, 8],   // desert – phrygian dominant flavour
  [0, 3, 5, 7, 10],     // volcano – minor pentatonic
  [0, 2, 4, 6, 7, 11],  // sky – lydian
];
const ROOTS = [62, 60, 57, 55, 64];
const midi = (n: number) => 440 * Math.pow(2, (n - 69) / 12);

export class AudioEngine {
  private ctx: AudioContext | null = null;
  private master!: GainNode;
  private musicBus!: GainNode;
  private sfxBus!: GainNode;
  private reverb!: ConvolverNode;
  musicOn = true;
  sfxOn = true;
  private world = 0;
  private nextNote = 0;
  private step = 0;
  private timer: ReturnType<typeof setInterval> | null = null;

  /** Must be called from a user gesture (browser autoplay policy). */
  unlock() {
    if (!this.ctx) {
      const AC = window.AudioContext || (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext;
      if (!AC) return;
      this.ctx = new AC();
      this.master = this.ctx.createGain();
      this.master.gain.value = 0.8;
      this.master.connect(this.ctx.destination);
      this.reverb = this.ctx.createConvolver();
      this.reverb.buffer = this.impulse(2.4);
      const wet = this.ctx.createGain(); wet.gain.value = 0.35;
      this.reverb.connect(wet).connect(this.master);
      this.musicBus = this.ctx.createGain();
      this.musicBus.gain.value = this.musicOn ? 0.32 : 0;
      this.musicBus.connect(this.master); this.musicBus.connect(this.reverb);
      this.sfxBus = this.ctx.createGain();
      this.sfxBus.gain.value = this.sfxOn ? 0.7 : 0;
      this.sfxBus.connect(this.master);
      const sfxWet = this.ctx.createGain(); sfxWet.gain.value = 0.4;
      this.sfxBus.connect(sfxWet).connect(this.reverb);
      this.startMusic();
    }
    if (this.ctx.state === 'suspended') void this.ctx.resume();
  }

  setMusic(on: boolean) { this.musicOn = on; if (this.ctx) this.musicBus.gain.setTargetAtTime(on ? 0.32 : 0, this.ctx.currentTime, 0.3); }
  setSfx(on: boolean) { this.sfxOn = on; if (this.ctx) this.sfxBus.gain.setTargetAtTime(on ? 0.7 : 0, this.ctx.currentTime, 0.05); }
  setWorld(w: number) { this.world = w; }
  suspend() { void this.ctx?.suspend(); }
  resume() { if (this.ctx) void this.ctx.resume(); }

  private impulse(sec: number): AudioBuffer {
    const ctx = this.ctx!;
    const len = Math.floor(ctx.sampleRate * sec);
    const buf = ctx.createBuffer(2, len, ctx.sampleRate);
    for (let ch = 0; ch < 2; ch++) {
      const d = buf.getChannelData(ch);
      for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / len, 3);
    }
    return buf;
  }

  private tone(freq: number, t: number, dur: number, opts: { type?: OscillatorType; gain?: number; bus?: GainNode; attack?: number; glide?: number; cutoff?: number } = {}) {
    const ctx = this.ctx!;
    const o = ctx.createOscillator();
    o.type = opts.type ?? 'triangle';
    o.frequency.setValueAtTime(freq, t);
    if (opts.glide) o.frequency.exponentialRampToValueAtTime(Math.max(20, freq * opts.glide), t + dur);
    const g = ctx.createGain();
    const a = opts.attack ?? 0.005;
    g.gain.setValueAtTime(0.0001, t);
    g.gain.linearRampToValueAtTime(opts.gain ?? 0.3, t + a);
    g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    let node: AudioNode = o;
    if (opts.cutoff) {
      const f = ctx.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = opts.cutoff;
      o.connect(f); node = f;
    }
    node.connect(g).connect(opts.bus ?? this.sfxBus);
    o.start(t); o.stop(t + dur + 0.05);
  }

  private noise(t: number, dur: number, gain: number, cutoff: number, type: BiquadFilterType = 'lowpass') {
    const ctx = this.ctx!;
    const buf = ctx.createBuffer(1, Math.floor(ctx.sampleRate * dur), ctx.sampleRate);
    const d = buf.getChannelData(0);
    for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
    const s = ctx.createBufferSource(); s.buffer = buf;
    const f = ctx.createBiquadFilter(); f.type = type; f.frequency.value = cutoff;
    const g = ctx.createGain();
    g.gain.setValueAtTime(gain, t); g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    s.connect(f).connect(g).connect(this.sfxBus);
    s.start(t);
  }

  play(name: Sfx, arg = 0) {
    if (!this.ctx || !this.sfxOn) return;
    const t = this.ctx.currentTime + 0.005;
    const scale = SCALES[this.world];
    const root = ROOTS[this.world] + 12;
    const note = (i: number) => midi(root + scale[i % scale.length] + 12 * Math.floor(i / scale.length));
    switch (name) {
      case 'select': this.tone(note(arg), t, 0.25, { type: 'sine', gain: 0.25 }); this.tone(note(arg) * 2, t, 0.12, { type: 'triangle', gain: 0.06 }); break;
      case 'word': [0, 2, 4, 7].forEach((k, i) => this.tone(note(k), t + i * 0.07, 0.5, { type: 'triangle', gain: 0.18 })); break;
      case 'step': this.tone(140, t, 0.18, { type: 'sine', gain: 0.4, glide: 0.5 }); this.noise(t, 0.08, 0.25, 900); break;
      case 'climb': this.noise(t, 0.05, 0.12, 1400); this.tone(220 + arg * 20, t, 0.07, { type: 'square', gain: 0.03, cutoff: 900 }); break;
      case 'coin': [0, 1].forEach((i) => this.tone(1318 * (i ? 1.5 : 1), t + i * 0.06, 0.25, { type: 'square', gain: 0.05, cutoff: 4000 })); break;
      case 'bonus': [4, 7, 9, 11].forEach((k, i) => this.tone(note(k), t + i * 0.05, 0.4, { type: 'sine', gain: 0.15 })); break;
      case 'hint': this.tone(note(5), t, 0.6, { type: 'sine', gain: 0.18, glide: 1.5 }); break;
      case 'complete':
        [0, 2, 4, 5, 7, 9].forEach((k, i) => this.tone(note(k), t + i * 0.09, 0.7, { type: 'triangle', gain: 0.18 }));
        [0, 4, 7].forEach((k) => this.tone(note(k) / 2, t + 0.55, 1.6, { type: 'sine', gain: 0.15, attack: 0.05 }));
        break;
      case 'wrong': this.tone(180, t, 0.3, { type: 'sawtooth', gain: 0.08, glide: 0.6, cutoff: 700 }); this.tone(170, t + 0.12, 0.3, { type: 'sawtooth', gain: 0.07, glide: 0.6, cutoff: 600 }); break;
      case 'slip': this.noise(t, 0.4, 0.2, 2500, 'bandpass'); this.tone(400, t, 0.4, { type: 'sine', gain: 0.1, glide: 0.4 }); break;
      case 'click': this.tone(900, t, 0.06, { type: 'sine', gain: 0.15 }); break;
      case 'shuffle': for (let i = 0; i < 5; i++) this.noise(t + i * 0.04, 0.05, 0.08, 3000, 'highpass'); break;
    }
  }

  // ---- generative ambient music -----------------------------------------
  private startMusic() {
    this.nextNote = this.ctx!.currentTime + 0.2;
    this.timer = setInterval(() => this.schedule(), 100);
  }
  private schedule() {
    const ctx = this.ctx!;
    if (ctx.state !== 'running') return;
    const beat = 60 / [72, 80, 66, 70, 76][this.world] / 2;
    while (this.nextNote < ctx.currentTime + 0.4) {
      const t = this.nextNote;
      const scale = SCALES[this.world];
      const root = ROOTS[this.world];
      const bar = Math.floor(this.step / 16);
      const prog = [0, 3, 4, 2][bar % 4];
      if (this.step % 16 === 0) {
        // pad chord
        [0, 2, 4].forEach((k) => {
          const deg = prog + k;
          const n = root - 12 + scale[deg % scale.length] + 12 * Math.floor(deg / scale.length);
          this.tone(midi(n), t, beat * 16, { type: 'sine', gain: 0.09, bus: this.musicBus, attack: 1.2 });
          this.tone(midi(n + 12), t, beat * 14, { type: 'triangle', gain: 0.025, bus: this.musicBus, attack: 1.5, cutoff: 1200 });
        });
      }
      // sparse pluck melody
      const h = Math.sin(this.step * 12.9898 + bar * 78.233) * 43758.5453;
      const r = h - Math.floor(h);
      if (r > 0.55 && this.step % 2 === 0) {
        const deg = prog + Math.floor(r * 10) % 7;
        const n = root + 12 + scale[deg % scale.length] + 12 * Math.floor(deg / scale.length);
        this.tone(midi(n), t, beat * 3, { type: 'triangle', gain: 0.05, bus: this.musicBus, cutoff: 2400 });
      }
      this.nextNote += beat;
      this.step++;
    }
  }
}

export const audio = new AudioEngine();
