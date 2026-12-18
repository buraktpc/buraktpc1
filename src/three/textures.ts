import * as THREE from 'three';

// Procedural canvas textures (no image files → tiny download, offline-friendly).
function canvas(w: number, h: number): [HTMLCanvasElement, CanvasRenderingContext2D] {
  const c = document.createElement('canvas');
  c.width = w; c.height = h;
  return [c, c.getContext('2d')!];
}
function finish(c: HTMLCanvasElement, repeat = false): THREE.CanvasTexture {
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  t.anisotropy = 4;
  if (repeat) t.wrapS = t.wrapT = THREE.RepeatWrapping;
  return t;
}

let seed = 7;
const rnd = () => ((seed = (seed * 16807) % 2147483647) / 2147483647);

export function woodTexture(base = '#a8703e', dark = '#6e4421'): THREE.CanvasTexture {
  const [c, g] = canvas(256, 64);
  g.fillStyle = base; g.fillRect(0, 0, 256, 64);
  for (let i = 0; i < 26; i++) {
    g.strokeStyle = i % 3 ? 'rgba(80,45,20,0.25)' : 'rgba(255,220,170,0.18)';
    g.lineWidth = 1 + rnd() * 2;
    g.beginPath();
    const y = rnd() * 64;
    g.moveTo(0, y);
    for (let x = 0; x <= 256; x += 16) g.lineTo(x, y + Math.sin(x * 0.03 + i) * 3 + (rnd() - 0.5) * 2);
    g.stroke();
  }
  for (let i = 0; i < 3; i++) {
    g.fillStyle = dark;
    g.globalAlpha = 0.5;
    g.beginPath(); g.ellipse(rnd() * 256, rnd() * 64, 6 + rnd() * 5, 3, 0, 0, Math.PI * 2); g.fill();
  }
  g.globalAlpha = 1;
  return finish(c, true);
}

export function stoneTexture(base = '#9d8a6a', speck = '#6f5f46'): THREE.CanvasTexture {
  const [c, g] = canvas(128, 128);
  g.fillStyle = base; g.fillRect(0, 0, 128, 128);
  for (let i = 0; i < 900; i++) {
    g.fillStyle = rnd() > 0.5 ? speck : 'rgba(255,255,255,0.15)';
    g.globalAlpha = 0.25 + rnd() * 0.3;
    g.fillRect(rnd() * 128, rnd() * 128, 1 + rnd() * 3, 1 + rnd() * 3);
  }
  g.globalAlpha = 0.5; g.strokeStyle = speck; g.lineWidth = 2;
  for (let i = 0; i < 4; i++) { g.beginPath(); g.moveTo(rnd() * 128, rnd() * 128); g.lineTo(rnd() * 128, rnd() * 128); g.stroke(); }
  g.globalAlpha = 1;
  return finish(c, true);
}

export function noiseTexture(a: string, b: string, size = 128, dots = 1500): THREE.CanvasTexture {
  const [c, g] = canvas(size, size);
  g.fillStyle = a; g.fillRect(0, 0, size, size);
  for (let i = 0; i < dots; i++) {
    g.fillStyle = b; g.globalAlpha = rnd() * 0.35;
    const r = 1 + rnd() * 3;
    g.beginPath(); g.arc(rnd() * size, rnd() * size, r, 0, Math.PI * 2); g.fill();
  }
  g.globalAlpha = 1;
  return finish(c, true);
}

const letterCache = new Map<string, THREE.CanvasTexture>();
export function letterTexture(ch: string): THREE.CanvasTexture {
  const hit = letterCache.get(ch);
  if (hit) return hit;
  const [c, g] = canvas(128, 128);
  g.font = '900 92px "Baloo 2", "Nunito", "Arial Rounded MT Bold", system-ui, sans-serif';
  g.textAlign = 'center'; g.textBaseline = 'middle';
  g.fillStyle = 'rgba(255,255,255,0.55)';
  g.fillText(ch, 64, 72);
  g.fillStyle = '#4a2a10';
  g.fillText(ch, 64, 68);
  const t = finish(c);
  letterCache.set(ch, t);
  return t;
}

export function glowTexture(color = '#ffffff'): THREE.CanvasTexture {
  const [c, g] = canvas(64, 64);
  const gr = g.createRadialGradient(32, 32, 0, 32, 32, 32);
  gr.addColorStop(0, color); gr.addColorStop(0.35, color); gr.addColorStop(1, 'rgba(255,255,255,0)');
  g.fillStyle = gr; g.fillRect(0, 0, 64, 64);
  return finish(c);
}

export function flakeTexture(): THREE.CanvasTexture {
  const [c, g] = canvas(32, 32);
  const gr = g.createRadialGradient(16, 16, 0, 16, 16, 16);
  gr.addColorStop(0, 'rgba(255,255,255,1)'); gr.addColorStop(0.5, 'rgba(255,255,255,0.7)'); gr.addColorStop(1, 'rgba(255,255,255,0)');
  g.fillStyle = gr; g.fillRect(0, 0, 32, 32);
  return finish(c);
}

export function waterTexture(): THREE.CanvasTexture {
  const [c, g] = canvas(64, 256);
  const gr = g.createLinearGradient(0, 0, 0, 256);
  gr.addColorStop(0, '#d9f3ff'); gr.addColorStop(1, '#7cc7ee');
  g.fillStyle = gr; g.fillRect(0, 0, 64, 256);
  for (let i = 0; i < 60; i++) {
    g.fillStyle = 'rgba(255,255,255,0.6)';
    g.fillRect(rnd() * 64, rnd() * 256, 1 + rnd() * 2, 10 + rnd() * 40);
  }
  return finish(c, true);
}

export function lavaTexture(): THREE.CanvasTexture {
  const [c, g] = canvas(128, 128);
  g.fillStyle = '#ff5a14'; g.fillRect(0, 0, 128, 128);
  for (let i = 0; i < 40; i++) {
    g.fillStyle = rnd() > 0.5 ? '#ffd23f' : '#7a1d06';
    g.globalAlpha = 0.5;
    g.beginPath(); g.ellipse(rnd() * 128, rnd() * 128, 4 + rnd() * 14, 3 + rnd() * 8, rnd() * 3, 0, Math.PI * 2); g.fill();
  }
  g.globalAlpha = 1;
  return finish(c, true);
}
