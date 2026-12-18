import { h } from './dom';
import { upper, type Lang } from '../core/text';
import { item } from '../core/catalog';

/**
 * Circular letter wheel. Drag across letters to build a word (released on
 * pointer-up), or tap letters one by one and press ✓. Dragging back onto the
 * previous letter un-selects the last one.
 */
export class LetterWheel {
  el: HTMLElement;
  private ring: HTMLElement;
  private svg: SVGSVGElement;
  private line: SVGPolylineElement;
  private tail: SVGLineElement;
  private nodes: HTMLElement[] = [];
  private letters: string[] = [];
  private order: number[] = [];      // slot index → displayed position
  private sel: number[] = [];        // selected slot indices
  private dragging = false;
  private moved = false;
  private startSlot = -1;
  onChange: (word: string) => void = () => {};
  onSubmit: (word: string) => void = () => {};
  onSelect: (count: number) => void = () => {};
  enabled = true;

  constructor(private lang: Lang) {
    this.svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    this.svg.setAttribute('class', 'wheel-lines');
    this.svg.setAttribute('viewBox', '0 0 100 100');
    this.line = document.createElementNS('http://www.w3.org/2000/svg', 'polyline');
    this.tail = document.createElementNS('http://www.w3.org/2000/svg', 'line');
    this.svg.append(this.line, this.tail);
    this.tail.style.display = 'none';
    this.ring = h('div', { class: 'wheel-ring' });
    this.el = h('div', { class: 'wheel', 'data-testid': 'wheel' }, this.svg, this.ring);
    this.el.addEventListener('pointerdown', (e) => this.down(e));
    this.el.addEventListener('pointermove', (e) => this.move(e));
    this.el.addEventListener('pointerup', (e) => this.up(e));
    this.el.addEventListener('pointercancel', () => this.cancel());
  }

  setTheme(id: string) {
    const it = item(id);
    this.el.style.setProperty('--w1', it.color);
    this.el.style.setProperty('--w2', it.color2 ?? it.color);
  }

  setLetters(letters: string[], lang: Lang) {
    this.lang = lang;
    this.letters = letters.slice();
    this.order = letters.map((_, i) => i);
    this.sel = [];
    this.ring.innerHTML = '';
    this.nodes = letters.map((l, i) => {
      const n = h('div', { class: 'wl', 'data-slot': String(i), 'data-letter': l }, h('span', {}, upper(l, lang)));
      this.ring.append(n);
      return n;
    });
    this.el.dataset.size = String(letters.length);
    this.layout(false);
    this.render();
  }

  private pos(slot: number): [number, number] {
    const n = this.letters.length;
    const k = this.order[slot];
    const a = -Math.PI / 2 + (k / n) * Math.PI * 2;
    const r = n <= 4 ? 32 : n <= 6 ? 34 : 35;
    return [50 + Math.cos(a) * r, 50 + Math.sin(a) * r];
  }

  private layout(animate: boolean) {
    this.nodes.forEach((n, i) => {
      const [x, y] = this.pos(i);
      n.style.transition = animate ? 'left .35s cubic-bezier(.5,1.6,.5,1), top .35s cubic-bezier(.5,1.6,.5,1), transform .15s' : 'transform .15s';
      n.style.left = `${x}%`; n.style.top = `${y}%`;
    });
  }

  shuffle() {
    const o = this.order.slice();
    for (let tries = 0; tries < 10; tries++) {
      for (let i = o.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [o[i], o[j]] = [o[j], o[i]]; }
      if (o.some((v, i) => v !== this.order[i])) break;
    }
    this.order = o;
    this.clear();
    this.el.classList.add('spin');
    setTimeout(() => this.el.classList.remove('spin'), 400);
    this.layout(true);
  }

  get word(): string { return this.sel.map((s) => this.letters[s]).join(''); }

  clear() { this.sel = []; this.render(); this.onChange(''); }
  backspace() { this.sel.pop(); this.render(); this.onChange(this.word); }
  submit() {
    const w = this.word;
    if (w) this.onSubmit(w);
    this.clear();
  }

  /** Briefly glow the wheel slot holding a suggested letter. */
  highlight(slot: number) {
    const n = this.nodes[slot];
    if (!n) return;
    n.classList.add('suggest');
    setTimeout(() => n.classList.remove('suggest'), 3000);
  }

  private slotAt(e: PointerEvent): number {
    const r = this.el.getBoundingClientRect();
    const x = ((e.clientX - r.left) / r.width) * 100, y = ((e.clientY - r.top) / r.height) * 100;
    let best = -1, bd = 1e9;
    this.nodes.forEach((_, i) => {
      const [px, py] = this.pos(i);
      const d = Math.hypot(px - x, py - y);
      if (d < bd) { bd = d; best = i; }
    });
    const hit = this.letters.length <= 5 ? 13 : 11;
    return bd <= hit ? best : -1;
  }

  private add(slot: number) {
    if (slot < 0) return;
    const at = this.sel.indexOf(slot);
    if (at === -1) { this.sel.push(slot); this.onSelect(this.sel.length); }
    else if (at === this.sel.length - 2) this.sel.pop(); // drag back to undo
    else return;
    this.render();
    this.onChange(this.word);
  }

  private down(e: PointerEvent) {
    if (!this.enabled) return;
    const slot = this.slotAt(e);
    if (slot < 0) return;
    e.preventDefault();
    this.el.setPointerCapture(e.pointerId);
    this.dragging = true; this.moved = false; this.startSlot = slot;
    if (!this.sel.includes(slot)) this.add(slot);
    else if (this.sel[this.sel.length - 1] === slot) { /* tap on last letter: keep */ }
    this.pointer = [e.clientX, e.clientY];
    this.renderTail();
  }
  private pointer: [number, number] | null = null;
  private move(e: PointerEvent) {
    if (!this.dragging) return;
    this.pointer = [e.clientX, e.clientY];
    const slot = this.slotAt(e);
    if (slot >= 0 && slot !== this.startSlot) this.moved = true;
    if (slot >= 0) this.add(slot);
    this.renderTail();
  }
  private up(e: PointerEvent) {
    if (!this.dragging) return;
    this.dragging = false; this.pointer = null;
    this.renderTail();
    try { this.el.releasePointerCapture(e.pointerId); } catch { /* ignore */ }
    // A drag across ≥2 letters submits; a tap keeps building (tap mode).
    if (this.moved && this.sel.length >= 2) this.submit();
  }
  private cancel() { this.dragging = false; this.pointer = null; this.clear(); }

  private render() {
    this.nodes.forEach((n, i) => n.classList.toggle('on', this.sel.includes(i)));
    this.line.setAttribute('points', this.sel.map((s) => this.pos(s).join(',')).join(' '));
    this.renderTail();
  }
  private renderTail() {
    // a zero-length line still draws a round cap, so hide it instead
    if (!this.pointer || !this.sel.length) { this.tail.style.display = 'none'; return; }
    this.tail.style.display = '';
    const r = this.el.getBoundingClientRect();
    const [x0, y0] = this.pos(this.sel[this.sel.length - 1]);
    this.tail.setAttribute('x1', String(x0)); this.tail.setAttribute('y1', String(y0));
    this.tail.setAttribute('x2', String(((this.pointer[0] - r.left) / r.width) * 100));
    this.tail.setAttribute('y2', String(((this.pointer[1] - r.top) / r.height) * 100));
  }
}
