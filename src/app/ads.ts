import { h, modal } from '../ui/dom';
import { S, fmt } from '../i18n';

/**
 * Rewarded-ad seam. The shipped build uses a simulated ad (a short countdown)
 * so the reward flow is fully playable offline; swap `ads` for an AdMob/LevelPlay
 * implementation in the native build.
 */
export interface AdService { showRewarded(): Promise<boolean> }

export const simulatedAds: AdService = {
  showRewarded() {
    return new Promise((resolve) => {
      let n = 3;
      const txt = h('p', { class: 'ad-count' }, fmt(S().adText, n));
      const bar = h('div', { class: 'ad-bar' }, h('i'));
      const close = modal(h('div', { class: 'ad-box' }, h('h2', {}, S().adTitle), h('div', { class: 'ad-art' }, '🏔️'), txt, bar), { dismissable: false });
      const timer = setInterval(() => {
        n--;
        if (n > 0) { txt.textContent = fmt(S().adText, n); return; }
        clearInterval(timer);
        txt.textContent = S().adDone;
        setTimeout(() => { close(); resolve(true); }, 500);
      }, 1000);
    });
  },
};
