import '@fontsource/baloo-2/latin-600.css';
import '@fontsource/baloo-2/latin-ext-600.css';
import '@fontsource/baloo-2/latin-800.css';
import '@fontsource/baloo-2/latin-ext-800.css';
import './style.css';
import { SaveStore } from './core/save';
import { setLang, getLang, setUiLang, S } from './i18n';
import { audio } from './audio';
import { Stage } from './three/stage';
import { assets } from './three/assets';
import { Rewards } from './app/rewards';
import { GameController } from './app/game';
import { simulatedAds } from './app/ads';
import { h, toast, coinIcon } from './ui/dom';
import { menuScreen, mapScreen, shopScreen, questsScreen, achievementsScreen, statsScreen, collectionScreen, settingsScreen, loginPopup, type Nav } from './ui/screens';
import { getLevel, worldOf } from './core/levels';
import { upper, type Lang } from './core/text';

type ScreenName = Parameters<Nav['open']>[0] | 'game';

class App implements Nav {
  store = new SaveStore();
  rewards = new Rewards(this.store);
  stage: Stage;
  game: GameController;
  ui = document.getElementById('ui')!;
  current: ScreenName = 'menu';

  constructor() {
    setLang(this.store.data.lang);
    setUiLang(this.store.data.uiLang);
    document.documentElement.lang = this.store.data.uiLang;
    audio.setMusic(this.store.data.settings.music);
    audio.setSfx(this.store.data.settings.sfx);
    this.stage = new Stage(document.getElementById('scene') as HTMLCanvasElement, this.store.data.equipped, this.store.data.settings.quality);
    this.game = new GameController(this.stage, this.store, this.rewards, simulatedAds, {
      toMap: () => this.open('map'), toMenu: () => this.open('menu'), refreshCoins: () => this.refreshCoins(),
    });
    this.rewards.onAchievement = (a) => setTimeout(() => toast(`${a.icon} ${S().achUnlocked} ${S().ach[a.id][0]}`, 'good'), 600);
    this.stage.onFrame = (dt) => { if (this.current === 'game') { this.rewards.addPlayTime(dt); this.game.tick(dt); } };
    // Show the world the player is currently in behind the menus.
    this.showBackdrop();
    this.open('menu');
    document.addEventListener('pointerdown', () => audio.unlock(), { once: true });
    document.addEventListener('visibilitychange', () => {
      if (document.hidden) { this.store.flush(); audio.suspend(); } else audio.resume();
    });
    window.addEventListener('pagehide', () => this.store.flush());
    setTimeout(() => loginPopup(this.rewards, this), 600);
    document.getElementById('loading')?.classList.add('done');
    // Debug/test hook (used by the automated end-to-end test).
    (window as unknown as { __game: unknown }).__game = { app: this };
  }

  private showBackdrop() {
    const id = Math.min(this.store.unlocked(), 60);
    const lvl = getLevel(getLang(), id);
    this.stage.loadLadder(lvl.words, worldOf(id), (w) => upper(w, getLang()));
    this.stage.climber.rebuild(this.store.data.equipped);
    this.stage.setMode(this.current === 'shop' ? 'closeup' : 'menu');
    audio.setWorld(worldOf(id));
  }

  play(level: number) {
    this.current = 'game';
    this.ui.innerHTML = '';
    this.stage.setMode('game');
    this.ui.append(this.game.el);
    this.game.start(level);
  }

  open(screen: Parameters<Nav['open']>[0]) {
    const wasGame = this.current === 'game';
    this.current = screen;
    this.store.rollDaily();
    this.stage.setMode(screen === 'shop' ? 'closeup' : 'menu');
    if (wasGame) this.showBackdrop();
    this.ui.innerHTML = '';
    const el = {
      menu: () => menuScreen(this.store, this, this.rewards),
      map: () => mapScreen(this.store, this, this.rewards),
      shop: () => shopScreen(this.store, this, this.rewards),
      quests: () => questsScreen(this.store, this, this.rewards),
      achievements: () => achievementsScreen(this.store, this),
      stats: () => statsScreen(this.store, this),
      collection: () => collectionScreen(this.store, this),
      settings: () => settingsScreen(this.store, this),
    }[screen]();
    this.ui.append(el);
  }

  setLang(l: Lang) {
    this.store.update((d) => { d.lang = l; });
    setLang(l);
    this.showBackdrop();
    this.open(this.current === 'game' ? 'menu' : (this.current as Parameters<Nav['open']>[0]));
  }

  setUiLang(l: Lang) {
    this.store.update((d) => { d.uiLang = l; });
    setUiLang(l);
    document.documentElement.lang = l;
    document.title = S().title;
    this.open(this.current === 'game' ? 'menu' : (this.current as Parameters<Nav['open']>[0]));
  }

  refreshCoins() {
    document.querySelectorAll('[data-coins]').forEach((el) => { el.innerHTML = ''; el.append(coinIcon(), String(this.store.data.coins)); });
    if (this.current === 'game') this.game.updateHud();
  }

  setQuality(q: 'high' | 'low') {
    this.store.update((d) => { d.settings.quality = q; });
    this.stage.setQuality(q);
    this.open('settings');
  }

  equipChanged() { this.stage.climber.rebuild(this.store.data.equipped); }
}

async function boot() {
  const bar = document.querySelector<HTMLElement>('#loading .ld-bar i');
  assets.onProgress = (p) => { if (bar) bar.style.width = `${Math.round(p * 100)}%`; };
  try {
    await assets.ready;
    new App();
  } catch (e) {
    console.error(e);
    document.getElementById('ui')!.append(h('div', { class: 'fatal' }, 'WebGL başlatılamadı / WebGL unavailable'));
  }
}
void boot();
