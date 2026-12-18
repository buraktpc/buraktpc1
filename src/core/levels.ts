import type { Lang } from './text';
import type { LevelData } from './levelValidate';

// Every language ships its own pre-validated level set (scripts/generate-levels.mjs).
const files = import.meta.glob('../data/levels-*.json', { eager: true, import: 'default' }) as Record<string, LevelData[]>;
const SETS = {} as Record<Lang, LevelData[]>;
for (const [path, data] of Object.entries(files)) {
  const lang = /levels-(\w+)\.json$/.exec(path)![1] as Lang;
  SETS[lang] = data;
}

export const LEVELS_PER_WORLD = 12;
export const WORLD_COUNT = 5;

export function getLevels(lang: Lang): LevelData[] {
  return SETS[lang] ?? SETS.tr;
}
export function getLevel(lang: Lang, id: number): LevelData {
  const set = getLevels(lang);
  return set[Math.max(0, Math.min(set.length - 1, id - 1))];
}
export function worldOf(id: number): number {
  return Math.min(WORLD_COUNT - 1, Math.floor((id - 1) / LEVELS_PER_WORLD));
}
