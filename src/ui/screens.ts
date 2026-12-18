import { h, modal, toast, coinIcon, formatTime } from './dom';
import { S, fmt, getLang } from '../i18n';
import { LANG_INFO } from '../core/text';
import { audio } from '../audio';
import { getLevels, LEVELS_PER_WORLD, WORLD_COUNT } from '../core/levels';
import { ITEMS, item, type Category } from '../core/catalog';
import { ACHIEVEMENTS, CHEST_EVERY, LOGIN_REWARDS, chestReward } from '../core/progression';
import { upper, LANGS, type Lang } from '../core/text';
import type { SaveStore } from '../core/save';
import type { Rewards } from '../app/rewards';

export interface Nav {
  play(level: number): void;
  open(screen: 'menu' | 'map' | 'shop' | 'quests' | 'achievements' | 'stats' | 'collection' | 'settings'): void;
  setLang(l: Lang): void;
  setUiLang(l: Lang): void;
  setQuality(q: 'high' | 'low'): void;
  refreshCoins(): void;
  equipChanged(): void;
}

const click = () => audio.play('click');
const header = (title: string, nav: Nav, store: SaveStore, back: 'menu' | 'map' = 'menu') =>
  h('div', { class: 'screen-head' },
    h('button', { class: 'icon-btn', 'aria-label': 'back', 'data-testid': 'back', onclick: () => { click(); nav.open(back); } }, '‹'),
    h('h1', {}, title),
    h('div', { class: 'coins-pill', 'data-coins': '' }, coinIcon(), String(store.data.coins)));

// ---------------------------------------------------------------- main menu
export function menuScreen(store: SaveStore, nav: Nav, rewards: Rewards): HTMLElement {
  const s = S();
  const next = Math.min(store.unlocked(), getLevels(getLang()).length);
  const dailyReady = store.data.daily.quests.some((q) => q.progress >= q.target && !q.claimed);
  const item = (icon: string, label: string, to: Parameters<Nav['open']>[0], dot = false) =>
    h('button', { class: 'menu-tile', 'data-testid': `menu-${to}`, onclick: () => { click(); nav.open(to); } }, h('span', { class: 'mt-ico' }, icon), h('span', {}, label), dot ? h('i', { class: 'dot' }) : null);
  const el = h('div', { class: 'screen menu-screen', 'data-testid': 'menu' },
    h('div', { class: 'menu-top' },
      h('div', { class: 'coins-pill', 'data-coins': '' }, coinIcon(), String(store.data.coins)),
      h('button', { class: 'icon-btn', 'aria-label': 'settings', onclick: () => { click(); nav.open('settings'); } }, '⚙')),
    h('div', { class: 'logo' },
      h('div', { class: 'logo-peak' }, '▲'),
      h('h1', {}, s.title),
      h('p', {}, s.subtitle)),
    h('div', { class: 'menu-bottom' },
      h('button', { class: 'btn play', 'data-testid': 'play', onclick: () => { audio.unlock(); click(); nav.play(next); } },
        h('span', {}, s.play), h('small', {}, fmt(s.continueLevel, next))),
      h('div', { class: 'menu-grid' },
        item('🗺️', s.map, 'map'), item('🛒', s.shop, 'shop'), item('📋', s.daily, 'quests', dailyReady),
        item('🏆', s.achievements, 'achievements'), item('📊', s.stats, 'stats'), item('📖', s.collection, 'collection'))));
  void rewards;
  return el;
}

// ---------------------------------------------------------------- level map
const WORLD_BG = [
  'linear-gradient(#bfe0f7,#eef7fd)', 'linear-gradient(#9fd88a,#dff3cf)', 'linear-gradient(#f6c486,#fbe6c4)',
  'linear-gradient(#5a2230,#b4482c)', 'linear-gradient(#b7d6ff,#ffe1f0)',
];
const WORLD_ICON = ['🏔️', '🌲', '🏜️', '🌋', '☁️'];
const WORLD_DECO = [['❄️', '🌲', '🧊', '⛰️'], ['🌳', '💧', '🍄', '🌿'], ['🌵', '🏛️', '🐪', '🌴'], ['🔥', '🪨', '🌋', '💥'], ['☁️', '🌈', '🏰', '✨']];

export function mapScreen(store: SaveStore, nav: Nav, rewards: Rewards): HTMLElement {
  const s = S(), lang = getLang();
  const levels = getLevels(lang);
  const unlocked = store.unlocked();
  const scroller = h('div', { class: 'map-scroll', 'data-testid': 'map' });
  const col = h('div', { class: 'map-col' });
  // build top → bottom (world 5 first) so level 1 is at the bottom
  for (let w = WORLD_COUNT - 1; w >= 0; w--) {
    const sec = h('div', { class: `map-world w${w}`, style: `background:${WORLD_BG[w]}` });
    sec.append(h('div', { class: 'world-title' }, h('span', {}, WORLD_ICON[w]), h('b', {}, `${s.world} ${w + 1}`), h('small', {}, s.worlds[w])));
    for (let i = LEVELS_PER_WORLD - 1; i >= 0; i--) {
      const id = w * LEVELS_PER_WORLD + i + 1;
      if (id > levels.length) continue;
      const x = 50 + Math.sin(id * 0.9) * 26;
      if (id % CHEST_EVERY === 0) {
        const n = id / CHEST_EVERY;
        const claimed = store.data.chests.includes(rewards.chestKey(lang, n));
        const ready = store.maxCompleted() >= id && !claimed;
        sec.append(h('div', { class: 'map-row' }, h('button', {
          class: `chest ${claimed ? 'claimed' : ready ? 'ready' : ''}`, style: `left:${100 - x}%`, 'data-testid': `chest-${n}`,
          onclick: () => {
            click();
            if (!ready) { toast(claimed ? S().claimed : `${S().locked} – ${S().level} ${id}`); return; }
            const r = rewards.claimChest(lang, n);
            audio.play('coin');
            nav.refreshCoins();
            modal(h('div', { class: 'chest-box' }, h('div', { class: 'big-emoji' }, '🎁'), h('h2', {}, S().chest), h('p', {}, fmt(S().chestText, r.coins)),
              r.item ? h('p', { class: 'good' }, fmt(S().unlockedItem, S().items[item(r.item).id])) : null));
            nav.open('map');
          },
        }, claimed ? '📭' : '🎁', h('small', {}, `+${chestReward(n)}`))));
      }
      const stars = store.data.stars[lang][id] ?? 0;
      const state = id < unlocked ? 'done' : id === unlocked ? 'current' : 'locked';
      const node = h('button', {
        class: `node ${state}`, style: `left:${x}%`, 'data-testid': `node-${id}`, 'data-level': String(id),
        onclick: () => { click(); if (state === 'locked') { toast(S().locked); return; } audio.unlock(); nav.play(id); },
      }, h('span', { class: 'num' }, state === 'locked' ? '🔒' : String(id)),
      state !== 'locked' ? h('span', { class: 'nstars' }, ...[0, 1, 2].map((k) => h('i', { class: k < stars ? 'on' : '' }, '★'))) : null);
      const deco = id % 3 === 0 ? h('span', { class: 'deco', style: `left:${x > 50 ? 12 : 80}%` }, WORLD_DECO[w][id % 4]) : null;
      sec.append(h('div', { class: 'map-row' }, node, deco));
    }
    col.append(sec);
  }
  scroller.append(col);
  const el = h('div', { class: 'screen map-screen' }, header(s.map, nav, store), scroller,
    h('div', { class: 'map-foot' }, h('span', {}, `★ ${store.totalStars()} / ${levels.length * 3}`)));
  requestAnimationFrame(() => {
    const cur = scroller.querySelector('.node.current') ?? scroller.querySelector('[data-level="1"]');
    cur?.scrollIntoView({ block: 'center' });
  });
  return el;
}

// ---------------------------------------------------------------- shop
export function shopScreen(store: SaveStore, nav: Nav, rewards: Rewards, tab: Category = 'outfit'): HTMLElement {
  const s = S(), lang = getLang();
  const cats: Category[] = ['outfit', 'backpack', 'gear', 'skin', 'wheel'];
  const list = h('div', { class: 'shop-list' });
  const tabs = h('div', { class: 'tabs' });
  const render = (cat: Category) => {
    tabs.innerHTML = '';
    cats.forEach((c) => tabs.append(h('button', { class: `tab ${c === cat ? 'on' : ''}`, onclick: () => { click(); render(c); } }, s.cats[c])));
    list.innerHTML = '';
    for (const it of ITEMS.filter((i) => i.cat === cat)) {
      const owned = store.data.owned.includes(it.id);
      const eq = store.data.equipped[it.cat] === it.id;
      const swatch = h('div', { class: `swatch ${it.cat}`, style: `--c1:${it.color};--c2:${it.color2 ?? it.color}` }, shopIcon(it.cat, it.extra));
      const btn = eq ? h('button', { class: 'btn small', disabled: 'true' }, s.equipped)
        : owned ? h('button', { class: 'btn small primary', onclick: () => { click(); rewards.equip(it.id); nav.equipChanged(); render(cat); } }, s.equip)
          : h('button', { class: 'btn small gold', 'data-testid': `buy-${it.id}`, onclick: () => {
            if (rewards.buy(it.id)) { audio.play('coin'); nav.equipChanged(); nav.refreshCoins(); render(cat); } else toast(s.notEnough, 'bad');
          } }, coinIcon(), String(it.price));
      list.append(h('div', { class: `shop-item ${eq ? 'eq' : ''}` }, swatch, h('div', { class: 'si-name' }, S().items[it.id]), btn));
    }
  };
  render(tab);
  const preview = h('div', { class: 'shop-preview' });
  return h('div', { class: 'screen shop-screen', 'data-testid': 'shop' }, header(s.shop, nav, store), preview, tabs, list);
}
function shopIcon(cat: Category, extra?: string): string {
  if (cat === 'outfit') return '🧥';
  if (cat === 'backpack') return '🎒';
  if (cat === 'wheel') return '◎';
  if (cat === 'gear') return { axe: '⛏️', rope: '🪢', lantern: '🏮', flag: '🚩' }[extra ?? 'axe'] ?? '⛏️';
  return { beanie: '🧢', ranger: '🤠', explorer: '🧭', yeti: '❄️' }[extra ?? 'beanie'] ?? '🧢';
}

// ---------------------------------------------------------------- quests + login
export function questsScreen(store: SaveStore, nav: Nav, rewards: Rewards): HTMLElement {
  const s = S();
  store.rollDaily();
  const list = h('div', { class: 'card-list' });
  store.data.daily.quests.forEach((q, i) => {
    const done = q.progress >= q.target;
    list.append(h('div', { class: 'card quest' },
      h('div', { class: 'q-text' }, fmt(s.quest[q.kind], q.target),
        h('div', { class: 'qbar' }, h('i', { style: `width:${(q.progress / q.target) * 100}%` })), h('small', {}, `${q.progress}/${q.target}`)),
      q.claimed ? h('button', { class: 'btn small', disabled: 'true' }, s.claimed)
        : h('button', { class: `btn small ${done ? 'gold' : ''}`, disabled: done ? undefined : 'true', onclick: () => { rewards.claimQuest(i); audio.play('coin'); nav.refreshCoins(); nav.open('quests'); } }, coinIcon(), `${q.reward}`)));
  });
  const avail = rewards.loginAvailable();
  const cal = h('div', { class: 'login-cal' });
  const streak = store.data.login.streak;
  LOGIN_REWARDS.forEach((r, i) => {
    const claimedDay = avail < 0 ? i < (streak - 1) % 7 + 1 : i < avail;
    cal.append(h('div', { class: `day ${claimedDay ? 'got' : ''} ${i === avail ? 'today' : ''}` }, h('small', {}, fmt(s.loginDay, i + 1)), coinIcon(), h('b', {}, String(r))));
  });
  return h('div', { class: 'screen list-screen', 'data-testid': 'quests' }, header(s.daily, nav, store),
    h('h3', {}, s.dailyQuests), list,
    h('h3', {}, s.loginTitle), cal,
    avail >= 0 ? h('button', { class: 'btn gold', onclick: () => { rewards.claimLogin(); audio.play('coin'); nav.refreshCoins(); nav.open('quests'); } }, s.loginClaim) : null);
}

export function loginPopup(rewards: Rewards, nav: Nav) {
  const s = S();
  const day = rewards.loginAvailable();
  if (day < 0) return;
  const cal = h('div', { class: 'login-cal' }, ...LOGIN_REWARDS.map((r, i) => h('div', { class: `day ${i < day ? 'got' : ''} ${i === day ? 'today' : ''}` }, h('small', {}, fmt(s.loginDay, i + 1)), coinIcon(), h('b', {}, String(r)))));
  const close = modal(h('div', { class: 'login-box', 'data-testid': 'login' }, h('h2', {}, s.loginTitle), cal,
    h('button', { class: 'btn gold', onclick: () => { audio.unlock(); rewards.claimLogin(); audio.play('coin'); nav.refreshCoins(); close(); } }, s.loginClaim)), { dismissable: false });
}

// ---------------------------------------------------------------- achievements
export function achievementsScreen(store: SaveStore, nav: Nav): HTMLElement {
  const s = S(), lang = getLang();
  const ctx = { maxLevel: Math.max(store.maxCompleted('tr'), store.maxCompleted('en')) };
  const list = h('div', { class: 'card-list' });
  for (const a of ACHIEVEMENTS) {
    const got = store.data.achievements.includes(a.id);
    const p = a.check(store.data.stats, ctx);
    list.append(h('div', { class: `card ach ${got ? 'got' : ''}` }, h('span', { class: 'ach-ico' }, a.icon),
      h('div', { class: 'q-text' }, h('b', {}, S().ach[a.id][0]), h('small', {}, S().ach[a.id][1]), h('div', { class: 'qbar' }, h('i', { style: `width:${p * 100}%` }))),
      h('span', { class: 'ach-r' }, got ? '✔' : h('span', {}, coinIcon(), String(a.reward)))));
  }
  return h('div', { class: 'screen list-screen', 'data-testid': 'achievements' }, header(s.achievements, nav, store), list);
}

// ---------------------------------------------------------------- stats
export function statsScreen(store: SaveStore, nav: Nav): HTMLElement {
  const s = S(), st = store.data.stats, T = s.statsT;
  const rows: [string, string][] = [
    [T.bestLevel, String(store.maxCompleted())], [T.totalStars, String(store.totalStars())],
    [T.levelsCompleted, String(st.levelsCompleted)], [T.wordsFound, String(st.wordsFound)], [T.bonusWords, String(st.bonusWords)],
    [T.perfectLevels, String(st.perfectLevels)], [T.hintsUsed, String(st.hintsUsed)], [T.mistakes, String(st.mistakes)],
    [T.bestStreak, String(st.bestStreak)], [T.playSeconds, formatTime(st.playSeconds)],
  ];
  return h('div', { class: 'screen list-screen', 'data-testid': 'stats' }, header(s.stats, nav, store),
    h('div', { class: 'stat-grid' }, ...rows.map(([k, v]) => h('div', { class: 'stat' }, h('b', {}, v), h('small', {}, k)))));
}

// ---------------------------------------------------------------- collection
export function collectionScreen(store: SaveStore, nav: Nav): HTMLElement {
  const s = S(), lang = getLang();
  const words = store.data.collection[lang].slice().sort((a, b) => a.localeCompare(b, lang));
  const grouped = new Map<string, string[]>();
  for (const w of words) { const k = upper(w[0], lang); grouped.set(k, [...(grouped.get(k) ?? []), w]); }
  const body = words.length ? h('div', { class: 'collection' }, ...[...grouped].map(([k, ws]) =>
    h('div', { class: 'col-group' }, h('h4', {}, k), h('div', { class: 'chips' }, ...ws.map((w) => h('span', { class: 'chip' }, upper(w, lang)))))))
    : h('p', { class: 'muted center' }, s.collectionEmpty);
  return h('div', { class: 'screen list-screen', 'data-testid': 'collection' }, header(s.collection, nav, store),
    h('p', { class: 'muted center' }, `${words.length} ${s.words}`), body);
}

// ---------------------------------------------------------------- settings
export function settingsScreen(store: SaveStore, nav: Nav): HTMLElement {
  const s = S(), set = store.data.settings;
  const toggle = (label: string, key: 'music' | 'sfx' | 'vibration') => h('div', { class: 'set-row' }, h('span', {}, label),
    h('button', { class: `switch ${set[key] ? 'on' : ''}`, 'data-testid': `set-${key}`, onclick: (e: MouseEvent) => {
      store.update((d) => { d.settings[key] = !d.settings[key]; });
      (e.currentTarget as HTMLElement).classList.toggle('on', store.data.settings[key]);
      audio.setMusic(store.data.settings.music); audio.setSfx(store.data.settings.sfx); click();
    } }, h('i')));
  const langSelect = (label: string, value: Lang, testid: string, onPick: (l: Lang) => void) => h('div', { class: 'set-row' }, h('span', {}, label),
    (() => {
      const sel = h('select', { class: 'lang-select', 'data-testid': testid, onchange: (e: Event) => { click(); onPick((e.target as HTMLSelectElement).value as Lang); } },
        ...LANGS.map((l) => h('option', { value: l, selected: l === value ? 'true' : undefined }, `${LANG_INFO[l].flag} ${LANG_INFO[l].name}`)));
      return sel;
    })());
  const q = store.data.settings.quality;
  return h('div', { class: 'screen list-screen', 'data-testid': 'settings' }, header(s.settings, nav, store),
    h('div', { class: 'card-list' },
      toggle('🎵 ' + s.music, 'music'), toggle('🔊 ' + s.sfx, 'sfx'), toggle('📳 ' + s.vibration, 'vibration'),
      langSelect('🌐 ' + s.uiLanguage, store.data.uiLang, 'ui-lang', (l) => nav.setUiLang(l)),
      langSelect('🔤 ' + s.wordLanguage, store.data.lang, 'word-lang', (l) => nav.setLang(l)),
      h('div', { class: 'set-row' }, h('span', {}, '✨ ' + s.quality), h('div', { class: 'seg' },
        h('button', { class: q === 'high' ? 'on' : '', onclick: () => { click(); nav.setQuality('high'); } }, s.qualityHigh),
        h('button', { class: q === 'low' ? 'on' : '', onclick: () => { click(); nav.setQuality('low'); } }, s.qualityLow))),
      h('div', { class: 'card' }, h('b', {}, '☁ ' + s.cloud), h('p', { class: 'muted' }, s.cloudNote),
        h('div', { class: 'btn-row' },
          h('button', { class: 'btn small', onclick: async () => {
            const code = store.exportCode();
            try { await navigator.clipboard.writeText(code); toast(s.copied, 'good'); } catch { window.prompt(s.exportSave, code); }
          } }, s.exportSave),
          h('button', { class: 'btn small', onclick: () => {
            const code = window.prompt(s.importPrompt);
            if (!code) return;
            if (store.importCode(code)) { toast(s.importOk, 'good'); nav.setUiLang(store.data.uiLang); nav.setLang(store.data.lang); } else toast(s.importFail, 'bad');
          } }, s.importSave))),
      h('button', { class: 'btn danger', onclick: () => { if (window.confirm(s.resetConfirm)) { store.reset(); nav.equipChanged(); nav.open('menu'); } } }, s.resetProgress)),
    h('p', { class: 'muted center small' }, 'v0.1.0'));
}
