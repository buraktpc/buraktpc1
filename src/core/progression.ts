// Daily quests, login calendar, achievements and level rewards.
export type QuestKind = 'words' | 'levels' | 'stars3' | 'bonus' | 'hints';
export interface QuestDef { kind: QuestKind; target: number; reward: number }
export interface QuestState extends QuestDef { progress: number; claimed: boolean }

const QUEST_POOL: QuestDef[] = [
  { kind: 'words', target: 15, reward: 40 },
  { kind: 'words', target: 30, reward: 80 },
  { kind: 'levels', target: 3, reward: 60 },
  { kind: 'levels', target: 5, reward: 100 },
  { kind: 'stars3', target: 2, reward: 70 },
  { kind: 'bonus', target: 3, reward: 50 },
  { kind: 'hints', target: 1, reward: 20 },
];

export const LOGIN_REWARDS = [25, 40, 60, 80, 100, 150, 250];

export function todayKey(d = new Date()): string {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}
export function daysBetween(a: string, b: string): number {
  return Math.round((Date.parse(b) - Date.parse(a)) / 86400000);
}

/** Three quests chosen deterministically from the date (different kinds). */
export function questsFor(date: string): QuestState[] {
  let h = 0;
  for (const c of date) h = (h * 31 + c.charCodeAt(0)) >>> 0;
  const picked: QuestDef[] = [];
  const kinds = new Set<QuestKind>();
  for (let i = 0; picked.length < 3 && i < 50; i++) {
    h = (h * 1103515245 + 12345) >>> 0;
    const q = QUEST_POOL[h % QUEST_POOL.length];
    if (kinds.has(q.kind)) continue;
    kinds.add(q.kind);
    picked.push(q);
  }
  return picked.map((q) => ({ ...q, progress: 0, claimed: false }));
}

export interface Stats {
  wordsFound: number;
  levelsCompleted: number;
  bonusWords: number;
  hintsUsed: number;
  mistakes: number;
  perfectLevels: number;
  playSeconds: number;
  itemsBought: number;
  bestStreak: number;
}
export const EMPTY_STATS: Stats = {
  wordsFound: 0, levelsCompleted: 0, bonusWords: 0, hintsUsed: 0, mistakes: 0,
  perfectLevels: 0, playSeconds: 0, itemsBought: 0, bestStreak: 0,
};

export interface AchievementDef {
  id: string;
  icon: string;
  reward: number;
  name: { tr: string; en: string };
  desc: { tr: string; en: string };
  check: (s: Stats, ctx: { maxLevel: number }) => number; // 0..1 progress
}
const ratio = (v: number, t: number) => Math.min(1, v / t);
export const ACHIEVEMENTS: AchievementDef[] = [
  { id: 'first_step', icon: '🥾', reward: 25, name: { tr: 'İlk Adım', en: 'First Step' }, desc: { tr: 'İlk bölümü tamamla', en: 'Complete your first level' }, check: (s) => ratio(s.levelsCompleted, 1) },
  { id: 'climber10', icon: '🧗', reward: 75, name: { tr: 'Tırmanıcı', en: 'Climber' }, desc: { tr: '10 bölüm tamamla', en: 'Complete 10 levels' }, check: (s) => ratio(s.levelsCompleted, 10) },
  { id: 'world1', icon: '🏔️', reward: 150, name: { tr: 'Karlı Zirve', en: 'Snowy Peak' }, desc: { tr: 'Karlı Dağlar dünyasını bitir', en: 'Finish the Snowy Mountains' }, check: (_s, c) => ratio(c.maxLevel, 12) },
  { id: 'world3', icon: '🏜️', reward: 300, name: { tr: 'Çöl Gezgini', en: 'Desert Wanderer' }, desc: { tr: 'Çöl Macerası dünyasını bitir', en: 'Finish the Desert Adventure' }, check: (_s, c) => ratio(c.maxLevel, 36) },
  { id: 'all_worlds', icon: '☁️', reward: 1000, name: { tr: 'Gökyüzü Efsanesi', en: 'Sky Legend' }, desc: { tr: 'Tüm dünyaları bitir', en: 'Finish every world' }, check: (_s, c) => ratio(c.maxLevel, 60) },
  { id: 'words100', icon: '📖', reward: 100, name: { tr: 'Kelime Avcısı', en: 'Word Hunter' }, desc: { tr: '100 kelime bul', en: 'Find 100 words' }, check: (s) => ratio(s.wordsFound, 100) },
  { id: 'words300', icon: '📚', reward: 250, name: { tr: 'Sözlük Kurdu', en: 'Bookworm' }, desc: { tr: '300 kelime bul', en: 'Find 300 words' }, check: (s) => ratio(s.wordsFound, 300) },
  { id: 'bonus10', icon: '💎', reward: 80, name: { tr: 'Hazine Avcısı', en: 'Treasure Hunter' }, desc: { tr: '10 bonus kelime bul', en: 'Find 10 bonus words' }, check: (s) => ratio(s.bonusWords, 10) },
  { id: 'perfect5', icon: '⭐', reward: 120, name: { tr: 'Kusursuz', en: 'Flawless' }, desc: { tr: '5 bölümü 3 yıldızla bitir', en: 'Get 3 stars on 5 levels' }, check: (s) => ratio(s.perfectLevels, 5) },
  { id: 'shopper', icon: '🎒', reward: 50, name: { tr: 'Donanımlı', en: 'Well Equipped' }, desc: { tr: 'Mağazadan bir eşya al', en: 'Buy an item in the shop' }, check: (s) => ratio(s.itemsBought, 1) },
  { id: 'streak7', icon: '📅', reward: 200, name: { tr: 'Sadık Dağcı', en: 'Loyal Climber' }, desc: { tr: '7 gün üst üste giriş yap', en: 'Log in 7 days in a row' }, check: (s) => ratio(s.bestStreak, 7) },
];

/** Coins for finishing a level: base by difficulty, bonus per star, first clear only full. */
export function levelReward(wordCount: number, stars: number, firstClear: boolean): number {
  const base = 10 + wordCount * 4 + stars * 5;
  return firstClear ? base : Math.ceil(base / 3);
}
export const BONUS_WORD_COINS = 2;
export const CHEST_EVERY = 6;
export const chestReward = (n: number) => 60 + n * 15; // n = chest number (1-based)
