import { DEFAULT_EQUIP, ITEMS, type Category } from './catalog';
import { EMPTY_STATS, questsFor, todayKey, type QuestState, type Stats } from './progression';
import { LANGS, type Lang } from './text';

export interface SaveData {
  v: 1;
  /** puzzle (word) language */
  lang: Lang;
  /** interface language */
  uiLang: Lang;
  coins: number;
  /** stars per level id, per language (0/absent = not completed) */
  stars: Record<Lang, Record<number, number>>;
  owned: string[];
  equipped: Record<Category, string>;
  settings: { music: boolean; sfx: boolean; vibration: boolean; quality: 'high' | 'low' };
  daily: { date: string; quests: QuestState[] };
  login: { last: string; streak: number; claimedDate: string };
  stats: Stats;
  achievements: string[];
  collection: Record<Lang, string[]>;
  chests: string[];
  tutorialSeen: string[];
  /** best completion time in ms, keyed "<lang>:<level>" */
  bestTimes: Record<string, number>;
  updatedAt: number;
}

const KEY = 'kelime-zirvesi-save-v1';

function defaultQuality(): 'high' | 'low' {
  if (typeof navigator === 'undefined') return 'high';
  const mem = (navigator as Navigator & { deviceMemory?: number }).deviceMemory ?? 4;
  return (navigator.hardwareConcurrency ?? 4) < 4 || mem < 3 ? 'low' : 'high';
}
const perLang = <T>(make: () => T) => Object.fromEntries(LANGS.map((l) => [l, make()])) as Record<Lang, T>;

export function freshSave(): SaveData {
  return {
    v: 1,
    lang: 'tr',      // Turkish by default; other languages are optional extras
    uiLang: 'tr',
    coins: 100,
    stars: perLang(() => ({})),
    owned: ITEMS.filter((i) => i.price === 0).map((i) => i.id),
    equipped: { ...DEFAULT_EQUIP },
    settings: { music: true, sfx: true, vibration: true, quality: defaultQuality() },
    daily: { date: todayKey(), quests: questsFor(todayKey()) },
    login: { last: '', streak: 0, claimedDate: '' },
    stats: { ...EMPTY_STATS },
    achievements: [],
    collection: perLang(() => [] as string[]),
    chests: [],
    tutorialSeen: [],
    bestTimes: {},
    updatedAt: Date.now(),
  };
}

/** Merge a possibly older/partial save over defaults so new fields always exist. */
export function migrate(raw: unknown): SaveData {
  const base = freshSave();
  if (!raw || typeof raw !== 'object') return base;
  const r = raw as Partial<SaveData>;
  return {
    ...base,
    ...r,
    v: 1,
    // the interface language decides the word language too
    lang: LANGS.includes(r.uiLang as Lang) ? (r.uiLang as Lang) : LANGS.includes(r.lang as Lang) ? (r.lang as Lang) : 'tr',
    uiLang: LANGS.includes(r.uiLang as Lang) ? (r.uiLang as Lang) : LANGS.includes(r.lang as Lang) ? (r.lang as Lang) : 'tr',
    stars: { ...base.stars, ...(r.stars ?? {}) },
    equipped: { ...base.equipped, ...(r.equipped ?? {}) },
    settings: { ...base.settings, ...(r.settings ?? {}) },
    stats: { ...base.stats, ...(r.stats ?? {}) },
    collection: { ...base.collection, ...(r.collection ?? {}) },
    owned: Array.from(new Set([...(base.owned), ...(r.owned ?? [])])),
    daily: r.daily?.quests ? r.daily : base.daily,
    login: { ...base.login, ...(r.login ?? {}) },
    bestTimes: { ...(r.bestTimes ?? {}) },
  };
}

export interface StorageLike { getItem(k: string): string | null; setItem(k: string, v: string): void; removeItem(k: string): void }

export class SaveStore {
  data: SaveData;
  private listeners = new Set<() => void>();
  private timer: ReturnType<typeof setTimeout> | null = null;

  constructor(private storage: StorageLike = localStorage) {
    let parsed: unknown = null;
    try { parsed = JSON.parse(storage.getItem(KEY) ?? 'null'); } catch { parsed = null; }
    this.data = migrate(parsed);
    this.rollDaily();
  }

  /** Mutate, then autosave (debounced) and notify UI. */
  update(fn: (d: SaveData) => void) {
    fn(this.data);
    this.data.updatedAt = Date.now();
    this.listeners.forEach((l) => l());
    if (this.timer) clearTimeout(this.timer);
    this.timer = setTimeout(() => this.flush(), 150);
  }
  flush() {
    if (this.timer) { clearTimeout(this.timer); this.timer = null; }
    try { this.storage.setItem(KEY, JSON.stringify(this.data)); } catch (e) { console.warn('save failed', e); }
  }
  onChange(fn: () => void) { this.listeners.add(fn); return () => this.listeners.delete(fn); }

  reset() {
    const { lang, uiLang } = this.data;
    this.data = freshSave();
    this.data.lang = lang;
    this.data.uiLang = uiLang;
    this.update(() => {});
    this.flush();
  }

  rollDaily() {
    const t = todayKey();
    if (this.data.daily.date !== t) this.data.daily = { date: t, quests: questsFor(t) };
  }

  // ---- derived helpers -------------------------------------------------
  maxCompleted(lang: Lang = this.data.lang): number {
    const s = this.data.stars[lang];
    let n = 0;
    while (s[n + 1]) n++;
    return n;
  }
  unlocked(lang: Lang = this.data.lang): number { return this.maxCompleted(lang) + 1; }
  totalStars(lang: Lang = this.data.lang): number { return Object.values(this.data.stars[lang]).reduce((a, b) => a + b, 0); }

  // ---- cloud save ------------------------------------------------------
  /** Portable save code (base64 JSON + checksum) used for manual transfer/cloud. */
  exportCode(): string {
    const json = JSON.stringify(this.data);
    const b64 = btoa(unescape(encodeURIComponent(json)));
    return `KZ1.${checksum(json)}.${b64}`;
  }
  importCode(code: string): boolean {
    const m = /^KZ1\.([0-9a-z]+)\.(.+)$/.exec(code.trim());
    if (!m) return false;
    try {
      const json = decodeURIComponent(escape(atob(m[2])));
      if (checksum(json) !== m[1]) return false;
      this.data = migrate(JSON.parse(json));
      this.update(() => {});
      this.flush();
      return true;
    } catch { return false; }
  }
}

function checksum(s: string): string {
  let h = 2166136261;
  for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 16777619); }
  return (h >>> 0).toString(36);
}

/**
 * Cloud provider seam. The shipped build keeps progress on-device and offers a
 * transfer code; a real backend (Play Games Saved Games, iCloud KV, Firebase…)
 * plugs in by implementing this interface.
 */
export interface CloudProvider {
  readonly available: boolean;
  upload(code: string): Promise<void>;
  download(): Promise<string | null>;
}
export const localOnlyCloud: CloudProvider = {
  available: false,
  async upload() { throw new Error('cloud not configured'); },
  async download() { return null; },
};
