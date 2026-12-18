// Tiny DOM helpers – the UI is plain DOM over the WebGL canvas.
type Props = Record<string, unknown> & { class?: string; style?: string; onclick?: (e: MouseEvent) => void };
export function h<K extends keyof HTMLElementTagNameMap>(tag: K, props: Props = {}, ...children: (Node | string | null | undefined | false)[]): HTMLElementTagNameMap[K] {
  const el = document.createElement(tag);
  for (const [k, v] of Object.entries(props)) {
    if (v === undefined || v === null || v === false) continue;
    if (k === 'class') el.className = String(v);
    else if (k === 'style') el.setAttribute('style', String(v));
    else if (k.startsWith('on') && typeof v === 'function') el.addEventListener(k.slice(2), v as EventListener);
    else if (k === 'html') el.innerHTML = String(v);
    else el.setAttribute(k, String(v));
  }
  for (const c of children) if (c !== null && c !== undefined && c !== false) el.append(c);
  return el;
}

export const $ = <T extends HTMLElement = HTMLElement>(sel: string, root: ParentNode = document) => root.querySelector(sel) as T;

let toastTimer: ReturnType<typeof setTimeout> | null = null;
export function toast(text: string, kind: 'good' | 'bad' | 'info' = 'info') {
  let el = document.getElementById('toast');
  if (!el) { el = h('div', { id: 'toast' }); document.getElementById('ui')!.append(el); }
  el.textContent = text;
  el.className = `toast show ${kind}`;
  if (toastTimer) clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { el!.className = `toast ${kind}`; }, 1500);
}

/** Modal dialog. Returns a close function. */
export function modal(content: HTMLElement, opts: { onClose?: () => void; dismissable?: boolean; cls?: string } = {}): () => void {
  const back = h('div', { class: 'modal-back' });
  const box = h('div', { class: `modal ${opts.cls ?? ''}` }, content);
  back.append(box);
  const close = () => { back.classList.add('out'); setTimeout(() => back.remove(), 200); opts.onClose?.(); };
  if (opts.dismissable !== false) back.addEventListener('pointerdown', (e) => { if (e.target === back) close(); });
  document.getElementById('ui')!.append(back);
  return close;
}

export function coinIcon() { return h('span', { class: 'coin-ico' }); }

export function vibrate(on: boolean, pattern: number | number[]) {
  if (on && 'vibrate' in navigator) try { navigator.vibrate(pattern); } catch { /* ignore */ }
}

export function formatTime(sec: number): string {
  const hh = Math.floor(sec / 3600), mm = Math.floor((sec % 3600) / 60);
  return hh ? `${hh}h ${mm}m` : `${mm}m`;
}
