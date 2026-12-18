import type { SaveStore } from '../core/save';
import { ACHIEVEMENTS, BONUS_WORD_COINS, LOGIN_REWARDS, chestReward, daysBetween, levelReward, todayKey, type AchievementDef, type QuestKind } from '../core/progression';
import { ITEMS, item } from '../core/catalog';
import type { Lang } from '../core/text';

/** All economy/progression mutations go through here so they stay consistent. */
export class Rewards {
  onAchievement: (a: AchievementDef) => void = () => {};
  constructor(private store: SaveStore) {}

  private quest(kind: QuestKind, n = 1) {
    this.store.rollDaily();
    for (const q of this.store.data.daily.quests) if (q.kind === kind) q.progress = Math.min(q.target, q.progress + n);
  }

  wordFound(word: string, lang: Lang) {
    this.store.update((d) => {
      d.stats.wordsFound++;
      if (!d.collection[lang].includes(word)) d.collection[lang].push(word);
      this.quest('words');
    });
    this.checkAchievements();
  }
  bonusFound(word: string, lang: Lang): number {
    this.store.update((d) => {
      d.stats.bonusWords++;
      d.coins += BONUS_WORD_COINS;
      if (!d.collection[lang].includes(word)) d.collection[lang].push(word);
      this.quest('bonus');
    });
    this.checkAchievements();
    return BONUS_WORD_COINS;
  }
  hintUsed() { this.store.update((d) => { d.stats.hintsUsed++; this.quest('hints'); }); }
  mistake() { this.store.update((d) => { d.stats.mistakes++; }); }
  addPlayTime(sec: number) { this.store.data.stats.playSeconds += sec; }

  spend(n: number): boolean {
    if (this.store.data.coins < n) return false;
    this.store.update((d) => { d.coins -= n; });
    return true;
  }
  earn(n: number) { this.store.update((d) => { d.coins += n; }); }

  /** Returns coins earned; records stars (keeps best). */
  levelComplete(lang: Lang, id: number, stars: number, words: number): { coins: number; firstClear: boolean } {
    const prev = this.store.data.stars[lang][id] ?? 0;
    const firstClear = prev === 0;
    const coins = levelReward(words, stars, firstClear);
    this.store.update((d) => {
      d.stars[lang][id] = Math.max(prev, stars);
      d.coins += coins;
      d.stats.levelsCompleted++;
      if (stars === 3) { d.stats.perfectLevels++; this.quest('stars3'); }
      this.quest('levels');
    });
    this.checkAchievements();
    return { coins, firstClear };
  }

  claimQuest(i: number): number {
    const q = this.store.data.daily.quests[i];
    if (!q || q.claimed || q.progress < q.target) return 0;
    this.store.update((d) => { d.daily.quests[i].claimed = true; d.coins += q.reward; });
    return q.reward;
  }

  /** Login calendar: returns the day index (0-6) available to claim today, or -1. */
  loginAvailable(): number {
    const l = this.store.data.login;
    const t = todayKey();
    if (l.claimedDate === t) return -1;
    const consecutive = l.last && daysBetween(l.last, t) === 1;
    return consecutive ? l.streak % LOGIN_REWARDS.length : 0;
  }
  claimLogin(): number {
    const day = this.loginAvailable();
    if (day < 0) return 0;
    const reward = LOGIN_REWARDS[day];
    this.store.update((d) => {
      const t = todayKey();
      d.login.streak = day === 0 ? 1 : d.login.streak + 1;
      d.login.last = t; d.login.claimedDate = t;
      d.coins += reward;
      d.stats.bestStreak = Math.max(d.stats.bestStreak, d.login.streak);
    });
    this.checkAchievements();
    return reward;
  }

  chestKey(lang: Lang, n: number) { return `${lang}:${n}`; }
  claimChest(lang: Lang, n: number): { coins: number; item?: string } {
    const key = this.chestKey(lang, n);
    if (this.store.data.chests.includes(key)) return { coins: 0 };
    const coins = chestReward(n);
    // Every second chest also grants a free cosmetic the player doesn't own yet.
    const free = n % 2 === 0 ? ITEMS.find((i) => i.price > 0 && i.price <= 300 && !this.store.data.owned.includes(i.id)) : undefined;
    this.store.update((d) => { d.chests.push(key); d.coins += coins; if (free) d.owned.push(free.id); });
    return { coins, item: free?.id };
  }

  buy(id: string): boolean {
    const it = item(id);
    if (this.store.data.owned.includes(id)) return true;
    if (!this.spend(it.price)) return false;
    this.store.update((d) => { d.owned.push(id); d.stats.itemsBought++; d.equipped[it.cat] = id; });
    this.checkAchievements();
    return true;
  }
  equip(id: string) {
    const it = item(id);
    if (!this.store.data.owned.includes(id)) return;
    this.store.update((d) => { d.equipped[it.cat] = id; });
  }

  checkAchievements() {
    const d = this.store.data;
    const ctx = { maxLevel: Math.max(this.store.maxCompleted('tr'), this.store.maxCompleted('en')) };
    for (const a of ACHIEVEMENTS) {
      if (d.achievements.includes(a.id)) continue;
      if (a.check(d.stats, ctx) >= 1) {
        this.store.update((s) => { s.achievements.push(a.id); s.coins += a.reward; });
        this.onAchievement(a);
      }
    }
  }
}
