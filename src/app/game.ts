import { LadderGame, type SubmitResult } from '../core/ladder';
import { getLevel, getLevels, worldOf } from '../core/levels';
import { upper } from '../core/text';
import { S, fmt, getLang } from '../i18n';
import { audio } from '../audio';
import { h, modal, toast, vibrate, coinIcon } from '../ui/dom';
import { LetterWheel } from '../ui/wheel';
import { STAND_Z, CLIMB_Z } from '../three/ladder';
import type { PathPoint } from '../three/climber';
import type { Stage } from '../three/stage';
import type { SaveStore } from '../core/save';
import type { Rewards } from './rewards';
import type { AdService } from './ads';

const HINT_COST = { reveal: 25, first: 15, suggest: 10, solve: 90, heart: 40 } as const;
type HintKind = keyof typeof HINT_COST;

export interface GameHost {
  toMap(): void;
  toMenu(): void;
  refreshCoins(): void;
}

/** Runs one level: HUD, wheel, word checks, climbing, hints, win/lose dialogs. */
export class GameController {
  el: HTMLElement;
  game!: LadderGame;
  levelId = 1;
  private wheel: LetterWheel;
  private preview: HTMLElement;
  private hud: Record<string, HTMLElement> = {};
  private submitBtn: HTMLElement;
  private lock = false;   // blocks input during the finishing sequence
  private closeDialog: (() => void) | null = null;
  playSeconds = 0;
  /** collected joker letters (normalized) */
  backpack: string[] = [];
  /** level time in seconds (only counts while playing) */
  elapsed = 0;
  private bagBtn!: HTMLElement;
  private timerShown = -1;

  constructor(private stage: Stage, private store: SaveStore, private rewards: Rewards, private ads: AdService, private host: GameHost) {
    this.wheel = new LetterWheel(getLang());
    this.preview = h('div', { class: 'preview', 'data-testid': 'preview' });
    this.submitBtn = h('button', { class: 'round-btn submit hidden', 'aria-label': 'submit', onclick: () => { audio.play('click'); this.wheel.submit(); } }, '✓');
    this.el = this.build();
    this.wheel.onChange = (w) => this.showPreview(w);
    this.wheel.onSelect = (n) => { audio.play('select', n - 1); vibrate(this.store.data.settings.vibration, 8); };
    this.wheel.onSubmit = (w) => this.submit(w);
  }

  private build(): HTMLElement {
    const H = this.hud;
    H.level = h('div', { class: 'hud-level' });
    H.bar = h('i');
    H.progress = h('div', { class: 'hud-progress' }, H.bar);
    H.hearts = h('div', { class: 'hud-hearts', 'data-testid': 'hearts' });
    H.hints = h('div', { class: 'hud-hints' });
    H.coins = h('div', { class: 'hud-coins' });
    H.time = h('div', { class: 'hud-time', 'data-testid': 'timer' }, '00:00');
    const top = h('div', { class: 'hud-top' },
      h('button', { class: 'icon-btn', 'aria-label': 'pause', 'data-testid': 'pause', onclick: () => this.pause() }, '❚❚'),
      h('div', { class: 'hud-center' }, H.level, H.progress, H.time),
      h('div', { class: 'hud-right' }, H.coins, h('div', { class: 'hud-row' }, H.hearts, H.hints)),
    );
    const panel = h('div', { class: 'bottom-panel' },
      this.preview,
      h('div', { class: 'wheel-wrap' },
        h('button', { class: 'round-btn del', 'aria-label': 'delete', 'data-testid': 'delete', onclick: () => { audio.play('click'); this.wheel.backspace(); } }, '⌫'),
        this.wheel.el,
        h('button', { class: 'round-btn hint', 'aria-label': 'hint', 'data-testid': 'hint', onclick: () => this.openHints() }, '💡', h('b', { class: 'hint-badge' })),
        h('button', { class: 'shuffle-btn', 'aria-label': 'shuffle', 'data-testid': 'shuffle', onclick: () => { audio.play('shuffle'); this.wheel.shuffle(); } }, '⟳'),
        this.submitBtn,
        this.bagBtn = h('button', { class: 'round-btn bag', 'aria-label': 'backpack', 'data-testid': 'backpack', onclick: () => this.useBackpack() }, '🎒', h('b', { class: 'bag-badge' }), h('span', { class: 'bag-letters' })),
      ),
    );
    return h('div', { class: 'screen game-screen', 'data-testid': 'game' }, top, panel);
  }

  start(id: number) {
    const lang = getLang();
    const total = getLevels(lang).length;
    this.levelId = Math.max(1, Math.min(total, id));
    const level = getLevel(lang, this.levelId);
    this.game = new LadderGame(level, lang);
    this.lock = false;
    const world = worldOf(this.levelId);
    const newWorld = world !== this.stage.world && this.levelId % 12 === 1 && this.levelId > 1;
    this.stage.loadLadder(level.words, world, (w) => upper(w, lang));
    this.stage.climber.rebuild(this.store.data.equipped);
    const ladder = this.stage.ladder!;
    this.stage.climber.setPosition(ladder.ladderX[0] + 1.3, 0, STAND_Z);
    // Joker letters wait on every other ladder: letters of words further up.
    this.backpack = [];
    this.elapsed = 0; this.timerShown = -1;
    const words = this.game.words;
    for (let k = 1; k < words.length; k++) {
      if ((k + this.levelId) % 2 !== 0) continue;
      const src = words[Math.min(words.length - 1, k + 1)];
      const ch = [...src][(this.levelId * 3 + k) % src.length];
      ladder.addJoker(k, ch, upper(ch, lang));
    }
    audio.setWorld(world);
    this.wheel.setTheme(this.store.data.equipped.wheel);
    this.wheel.setLetters(level.letters, lang);
    this.wheel.enabled = true;
    this.stage.ladder!.setActive(0);
    this.showPreview('');
    this.updateHud();
    this.updateBag();
    if (newWorld) this.banner(S().newWorld, S().worlds[world]);
    this.maybeTutorial();
  }

  private banner(title: string, sub: string) {
    const b = h('div', { class: 'world-banner' }, h('small', {}, title), h('strong', {}, sub));
    this.el.append(b);
    setTimeout(() => b.remove(), 2600);
  }

  private maybeTutorial() {
    const key = `tut${this.levelId}`;
    if (this.levelId > 3 || this.store.data.tutorialSeen.includes(key)) return;
    const s = S();
    const text = this.levelId === 1 ? [s.tut1, s.tapAlt] : this.levelId === 2 ? [s.tut2, s.tutJoker] : [s.tut3];
    const hand = this.levelId === 1 ? h('div', { class: 'tut-hand' }, '👆') : null;
    const tip = h('div', { class: 'tutorial', 'data-testid': 'tutorial' },
      ...text.map((t) => h('p', {}, t)),
      h('button', { class: 'btn small', onclick: () => { tip.remove(); hand?.remove(); this.store.update((d) => d.tutorialSeen.push(key)); } }, s.gotIt));
    this.el.append(tip);
    if (hand) this.el.querySelector('.wheel-wrap')!.append(hand);
  }

  private showPreview(w: string) {
    this.preview.textContent = upper(w, getLang());
    this.preview.classList.toggle('empty', !w);
    this.submitBtn.classList.toggle('hidden', w.length === 0);
  }

  updateHud() {
    const g = this.game, s = S();
    const lvl = getLevel(getLang(), this.levelId);
    this.hud.level.textContent = `${s.level} ${this.levelId} · ${s.diff[lvl.difficulty]}`;
    this.hud.bar.style.width = `${(g.foundCount / g.words.length) * 100}%`;
    this.hud.hearts.innerHTML = '';
    const maxH = Math.max(g.hearts, lvl.hearts);
    for (let i = 0; i < maxH; i++) this.hud.hearts.append(h('span', { class: i < g.hearts ? 'heart' : 'heart lost' }, '❤'));
    this.hud.hints.textContent = `💡${g.freeHints}`;
    (this.el.querySelector('.hint-badge') as HTMLElement).textContent = g.freeHints > 0 ? String(g.freeHints) : '';
    this.hud.coins.innerHTML = '';
    this.hud.coins.append(coinIcon(), String(this.store.data.coins));
    this.stage.ladder?.setActive(g.active);
  }

  // ---- word submission ----------------------------------------------------
  submit(word: string) {
    if (this.lock || this.game.complete) return;
    const r = this.game.submit(word);
    this.handle(r);
  }

  private handle(r: SubmitResult) {
    const s = S(), set = this.store.data.settings;
    switch (r.kind) {
      case 'short': toast(s.tooShort); break;
      case 'already': toast(s.already); this.stage.ladder?.shake(r.index); break;
      case 'alreadyBonus': toast(s.already); break;
      case 'bonus': {
        const c = this.rewards.bonusFound(r.word, getLang());
        audio.play('bonus'); audio.play('coin');
        toast(fmt(s.bonus, c), 'good');
        break;
      }
      case 'wrong': {
        this.rewards.mistake();
        audio.play('wrong'); vibrate(set.vibration, [40, 40, 60]);
        this.preview.classList.add('shake'); setTimeout(() => this.preview.classList.remove('shake'), 400);
        this.stage.ladder?.shake(this.game.active);
        toast(s.wrong, 'bad');
        if (r.failed) { audio.play('slip'); this.stage.climber.fall(); this.wheel.enabled = false; setTimeout(() => this.failDialog(), 900); }
        else { this.stage.climber.slip(); audio.play('slip'); }
        break;
      }
      case 'target': this.onSolved(r, false); break;
    }
    this.updateHud();
  }

  private onSolved(r: Extract<SubmitResult, { kind: 'target' }>, fromHint: boolean) {
    const s = S();
    this.stage.ladder?.solve(r.index);
    audio.play('word');
    setTimeout(() => audio.play('step'), 250);
    vibrate(this.store.data.settings.vibration, 25);
    this.rewards.wordFound(this.game.words[r.index], getLang());
    if (!fromHint) toast(s.great[Math.floor(Math.random() * s.great.length)], 'good');
    if (r.climbTo > r.climbFrom) {
      setTimeout(() => {
        const climbSfx = setInterval(() => audio.play('climb', Math.random() * 4), 220);
        this.stage.follow(r.climbTo);
        this.stage.climber.travel(this.route(r.climbFrom, r.climbTo), () => {
          clearInterval(climbSfx);
          if (r.complete) this.finish();
        });
      }, 350);
    } else if (r.complete) this.finish();
    if (r.complete) { this.lock = true; this.wheel.enabled = false; }
    this.updateHud();
  }

  private finish() {
    const st = this.stage, ladder = st.ladder!;
    st.followY(ladder.summitY + 2);
    setTimeout(() => {
      const climbSfx = setInterval(() => audio.play('climb', Math.random() * 4), 180);
      const n = this.game.words.length;
      const path = this.route(n - 1, n);
      path.push({ x: 0.3, y: ladder.summitY, z: STAND_Z, mode: 'walk' });
      st.climber.travel(path, () => {
        clearInterval(climbSfx);
        st.climber.celebrate();
        st.burstConfetti(ladder.summitY + 1.5);
        audio.play('complete');
        vibrate(this.store.data.settings.vibration, [30, 60, 30, 60, 80]);
        setTimeout(() => this.completeDialog(), 1200);
      });
    }, 500);
  }

  /**
   * Route from standing on level `from` (-1 = ground) up to level `to`:
   * walk to each ladder, step onto it, climb, step off onto the next ledge.
   * Joker letters on the way are picked up.
   */
  private route(from: number, to: number): PathPoint[] {
    const ladder = this.stage.ladder!;
    const pts: PathPoint[] = [];
    for (let k = from + 1; k <= to; k++) {
      const x = ladder.ladderX[k], y0 = ladder.standY(k - 1), y1 = ladder.standY(k);
      pts.push({ x, y: y0, z: STAND_Z, mode: 'walk' });
      pts.push({ x, y: y0, z: CLIMB_Z, mode: 'step' });
      const mid = (y0 + y1) / 2 + 0.2;
      if (ladder.hasJoker(k)) pts.push({ x, y: mid - 0.9, z: CLIMB_Z, mode: 'climb', onReach: () => this.collectJoker(k) });
      pts.push({ x, y: y1, z: CLIMB_Z, mode: 'climb' });
      pts.push({ x, y: y1, z: STAND_Z, mode: 'step' });
    }
    return pts;
  }

  private collectJoker(k: number) {
    const ch = this.stage.ladder?.takeJoker(k);
    if (!ch) return;
    this.backpack.push(ch);
    audio.play('bonus');
    vibrate(this.store.data.settings.vibration, 15);
    toast(`🎒 ${S().jokerGot} ${upper(ch, getLang())}`, 'good');
    this.updateBag();
  }

  private updateBag() {
    const n = this.backpack.length;
    const badge = this.bagBtn.querySelector('.bag-badge') as HTMLElement, letters = this.bagBtn.querySelector('.bag-letters') as HTMLElement;
    badge.textContent = n ? String(n) : ''; badge.style.display = n ? '' : 'none';
    letters.textContent = this.backpack.map((c) => upper(c, getLang())).join(''); letters.style.display = n ? '' : 'none';
    this.bagBtn.classList.toggle('has', n > 0);
  }

  /** Place the first collected letter that still has an empty slot. */
  useBackpack() {
    if (this.lock || this.game.complete) return;
    const s = S();
    if (!this.backpack.length) { toast(s.backpackEmpty); return; }
    for (let i = 0; i < this.backpack.length; i++) {
      const r = this.game.placeLetter(this.backpack[i]);
      if (!r) continue;
      this.backpack.splice(i, 1);
      audio.play('hint');
      this.stage.ladder?.reveal(r.index, r.pos, 'hint');
      if (r.solved) this.onSolved(r.solved, true);
      this.updateBag(); this.updateHud();
      return;
    }
    toast(s.nothingToReveal);
  }

  /** Called every rendered frame while the game screen is open. */
  tick(dt: number) {
    if (this.lock || this.game?.complete || document.querySelector('.modal-back')) return;
    this.elapsed += dt;
    const sec = Math.floor(this.elapsed);
    if (sec !== this.timerShown) { this.timerShown = sec; this.hud.time.textContent = fmtTime(this.elapsed); }
  }

  private completeDialog() {
    const g = this.game, s = S();
    const stars = g.stars();
    const { coins } = this.rewards.levelComplete(getLang(), this.levelId, stars, g.words.length);
    const key = `${getLang()}:${this.levelId}`, ms = Math.round(this.elapsed * 1000);
    const prev = this.store.data.bestTimes[key];
    const record = prev === undefined || ms < prev;
    if (record) this.store.update((d) => { d.bestTimes[key] = ms; });
    this.host.refreshCoins();
    const total = getLevels(getLang()).length;
    const starEls = [0, 1, 2].map((i) => h('span', { class: `star ${i < stars ? 'got' : ''}`, style: `animation-delay:${0.2 + i * 0.25}s` }, '★'));
    setTimeout(() => audio.play('coin'), 600);
    const box = h('div', { class: 'complete', 'data-testid': 'complete' },
      h('h2', {}, s.complete),
      h('div', { class: 'stars' }, ...starEls),
      h('div', { class: 'time-line', 'data-testid': 'time' },
        h('span', {}, `⏱ ${s.time} `, h('b', {}, fmtTime(this.elapsed, true))),
        h('span', { class: 'muted' }, `${s.bestTime} ${fmtTime(Math.min(ms, prev ?? ms) / 1000, true)}`),
        record && prev !== undefined ? h('em', { class: 'record' }, s.newRecord) : null),
      h('div', { class: 'reward-line' }, coinIcon(), fmt(s.coinsEarned, coins)),
      h('p', { class: 'muted' }, fmt(s.bonusCount, g.bonusFound.size)),
      h('div', { class: 'words-found' }, ...g.words.map((w) => h('span', {}, upper(w, getLang())))),
      h('div', { class: 'btn-col' },
        this.levelId < total ? h('button', { class: 'btn primary', 'data-testid': 'next', onclick: () => { this.closeDialog?.(); this.start(this.levelId + 1); } }, s.next) : null,
        h('div', { class: 'btn-row' },
          h('button', { class: 'btn', onclick: () => { this.closeDialog?.(); this.start(this.levelId); } }, s.replay),
          h('button', { class: 'btn', onclick: () => { this.closeDialog?.(); this.host.toMap(); } }, s.map)),
      ));
    this.closeDialog = modal(box, { dismissable: false });
  }

  private failDialog() {
    const s = S();
    const box = h('div', { class: 'fail', 'data-testid': 'fail' },
      h('h2', {}, s.failed), h('div', { class: 'big-emoji' }, '🥶'), h('p', {}, s.failedText),
      h('div', { class: 'btn-col' },
        h('button', { class: 'btn primary', onclick: async () => { this.closeDialog?.(); if (await this.ads.showRewarded()) this.revive(1); else this.failDialog(); } }, '▶ ', s.watchAd),
        h('button', { class: 'btn', onclick: () => { if (this.rewards.spend(HINT_COST.heart)) { this.closeDialog?.(); this.revive(2); } else toast(s.notEnough, 'bad'); } }, fmt(s.buyHeart, HINT_COST.heart)),
        h('div', { class: 'btn-row' },
          h('button', { class: 'btn', onclick: () => { this.closeDialog?.(); this.start(this.levelId); } }, s.tryAgain),
          h('button', { class: 'btn', onclick: () => { this.closeDialog?.(); this.host.toMap(); } }, s.map))));
    this.closeDialog = modal(box, { dismissable: false });
  }

  private revive(n: number) {
    this.game.addHearts(n);
    this.stage.climber.revive();
    this.wheel.enabled = true;
    this.updateHud();
    this.host.refreshCoins();
  }

  // ---- hints ------------------------------------------------------------------
  private openHints() {
    if (this.lock) return;
    audio.play('click');
    const s = S(), g = this.game;
    const opt = (kind: HintKind, label: string, icon: string) => {
      const free = g.freeHints > 0 && kind !== 'solve' && kind !== 'heart';
      return h('div', { class: 'hint-opt', 'data-testid': `hint-${kind}` },
        h('span', { class: 'hint-ico' }, icon),
        h('span', { class: 'hint-label' }, label),
        h('button', { class: 'btn small primary', onclick: () => this.useHint(kind, free ? 'free' : 'coins') }, free ? s.free : h('span', {}, coinIcon(), String(HINT_COST[kind]))),
        h('button', { class: 'btn small ad', title: s.orAd, onclick: () => this.useHint(kind, 'ad') }, '▶'));
    };
    const box = h('div', { class: 'hints' },
      h('h2', {}, s.hintTitle),
      h('p', { class: 'muted' }, fmt(s.freeHints, g.freeHints)),
      opt('reveal', s.hintReveal, '🔤'), opt('first', s.hintFirst, '1️⃣'), opt('suggest', s.hintSuggest, '🎯'),
      opt('solve', s.hintSolve, '✨'), opt('heart', s.hintHeart, '❤'),
      h('button', { class: 'btn', onclick: () => close() }, s.back));
    const close = modal(box);
    this.closeDialog = close;
  }

  async useHint(kind: HintKind, pay: 'free' | 'coins' | 'ad') {
    const s = S(), g = this.game;
    // Check applicability before charging.
    const idx = g.active;
    if (kind !== 'heart' && idx < 0) { toast(s.nothingToReveal); return; }
    if (kind === 'first' && g.revealed[idx].has(0)) { toast(s.nothingToReveal); return; }
    if (pay === 'coins' && this.store.data.coins < HINT_COST[kind]) { toast(s.notEnough, 'bad'); return; }
    this.closeDialog?.();
    if (pay === 'ad' && !(await this.ads.showRewarded())) return;
    if (pay === 'coins') this.rewards.spend(HINT_COST[kind]);
    if (pay === 'free') g.freeHints--;
    this.rewards.hintUsed();
    audio.play('hint');
    const ladder = this.stage.ladder!;
    switch (kind) {
      case 'reveal': {
        const r = g.revealLetter();
        if (r) { ladder.reveal(r.index, r.pos, 'hint'); if (r.solved) this.onSolved(r.solved, true); }
        break;
      }
      case 'first': { const r = g.revealFirst(); if (r) ladder.reveal(r.index, r.pos, 'hint'); break; }
      case 'suggest': { const r = g.suggest(); if (r) { this.wheel.highlight(r.wheelSlot); toast(upper(r.letter, getLang()), 'good'); } break; }
      case 'solve': { const r = g.autoComplete(); if (r) this.onSolved(r, true); break; }
      case 'heart': g.addHearts(1); toast('❤ +1', 'good'); break;
    }
    this.updateHud();
    this.host.refreshCoins();
  }

  pause() {
    if (this.lock) return;
    audio.play('click');
    const s = S(), set = this.store.data.settings;
    const toggle = (label: string, key: 'music' | 'sfx' | 'vibration') => {
      const b = h('button', { class: `toggle ${set[key] ? 'on' : ''}`, onclick: () => {
        this.store.update((d) => { d.settings[key] = !d.settings[key]; });
        b.classList.toggle('on', this.store.data.settings[key]);
        audio.setMusic(this.store.data.settings.music); audio.setSfx(this.store.data.settings.sfx);
      } }, label);
      return b;
    };
    this.stage.paused = true;
    const close = modal(h('div', { class: 'pause', 'data-testid': 'pause-menu' },
      h('h2', {}, s.paused),
      h('div', { class: 'btn-row' }, toggle('🎵 ' + s.music, 'music'), toggle('🔊 ' + s.sfx, 'sfx'), toggle('📳 ' + s.vibration, 'vibration')),
      h('div', { class: 'btn-col' },
        h('button', { class: 'btn primary', onclick: () => close() }, s.resume),
        h('button', { class: 'btn', onclick: () => { close(); this.start(this.levelId); } }, s.restart),
        h('div', { class: 'btn-row' },
          h('button', { class: 'btn', onclick: () => { close(); this.host.toMap(); } }, s.map),
          h('button', { class: 'btn', onclick: () => { close(); this.host.toMenu(); } }, s.mainMenu)))),
    { onClose: () => { this.stage.paused = false; } });
  }
}

/** mm:ss, or mm:ss.cc with hundredths for results. */
export function fmtTime(sec: number, cents = false): string {
  const m = Math.floor(sec / 60), s = Math.floor(sec % 60);
  const base = `${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`;
  return cents ? `${base}.${String(Math.floor((sec % 1) * 100)).padStart(2, '0')}` : base;
}
