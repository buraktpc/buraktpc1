import { describe, expect, it } from 'vitest';
import fs from 'node:fs';
import { getLevels } from '../src/core/levels';
import { validateLevel } from '../src/core/levelValidate';
import { canForm, LANGS } from '../src/core/text';
import { BLOCK } from '../scripts/blocklist.mjs';

for (const lang of LANGS) {
  describe(`levels (${lang})`, () => {
    const levels = getLevels(lang);
    const dict = new Set<string>(fs.readFileSync(`wordlists/${lang}-dict.txt`, 'utf8').split('\n').filter(Boolean));

    it('ships 60 levels over 5 worlds', () => {
      expect(levels).toHaveLength(60);
      for (let w = 0; w < 5; w++) expect(levels.filter((l) => l.world === w)).toHaveLength(12);
    });

    it('every level is solvable and well-formed', () => {
      const problems = levels.flatMap((l) => validateLevel(l, dict));
      expect(problems).toEqual([]);
    });

    it('every wheel letter is used by the longest word (no decoy letters)', () => {
      for (const l of levels) {
        const longest = l.words.reduce((a, b) => (b.length > a.length ? b : a));
        expect(longest.length).toBe(l.letters.length);
        expect(canForm(longest, l.letters)).toBe(true);
      }
    });

    it('never repeats a target word across levels', () => {
      const all = levels.flatMap((l) => l.words);
      expect(new Set(all).size).toBe(all.length);
    });

    it('contains no blocked words', () => {
      const block = new Set(BLOCK[lang]);
      for (const l of levels) for (const w of [...l.words, ...l.bonus]) expect(block.has(w), w).toBe(false);
    });

    it('difficulty ramps up: wheel size and rung count never decrease by world', () => {
      for (let w = 1; w < 5; w++) {
        const prev = levels.filter((l) => l.world === w - 1), cur = levels.filter((l) => l.world === w);
        expect(Math.min(...cur.map((l) => l.letters.length))).toBeGreaterThanOrEqual(Math.max(...prev.map((l) => l.letters.length)) - 1);
        expect(Math.max(...cur.map((l) => l.words.length))).toBeGreaterThanOrEqual(Math.max(...prev.map((l) => l.words.length)));
      }
      expect(levels[0].difficulty).toBe('tutorial');
      expect(levels[59].difficulty).toBe('hard');
    });
  });
}
