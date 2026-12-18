// Generates deterministic, pre-validated ladder levels for every language.
//   node scripts/generate-levels.mjs
// Reads wordlists/<lang>-common.txt (targets) and wordlists/<lang>-dict.txt (bonus words)
// and writes src/data/levels-<lang>.json. Every level is checked: all target words
// can be built from the wheel letters, adjacent rungs share a letter, no duplicates.
import fs from 'node:fs';
import { LANGS } from '../src/core/text.ts';

const WORLDS = 5, PER_WORLD = 12;
// [wheelSize, wordCount, difficulty, hearts, freeHints] per level index inside a world
function plan(world, i) {
  if (world === 0) {
    if (i < 3) return [4, i === 0 ? 2 : 3, 'tutorial', 5, 3];
    if (i < 8) return [4, 3, 'easy', 5, 3];
    return [5, 4, 'easy', 4, 2];
  }
  if (world === 1) return i < 6 ? [5, 4, 'easy', 4, 2] : [5, 5, 'medium', 4, 2];
  if (world === 2) return i < 6 ? [6, 5, 'medium', 4, 2] : [6, 5, 'medium', 3, 2];
  if (world === 3) return i < 6 ? [6, 6, 'medium', 3, 1] : [6, 6, 'hard', 3, 1];
  return i < 6 ? [7, 6, 'hard', 3, 1] : [7, 7, 'hard', 3, 1];
}

function rng(seed) {
  let s = seed >>> 0;
  return () => ((s = (s * 1664525 + 1013904223) >>> 0) / 2 ** 32);
}
const counts = (w) => { const m = {}; for (const c of w) m[c] = (m[c] || 0) + 1; return m; };
function canForm(word, pool) {
  const p = { ...pool };
  for (const c of word) { if (!p[c]) return false; p[c]--; }
  return true;
}
const shares = (a, b) => [...a].some((c) => b.includes(c));

function generate(lang) {
  const common = fs.readFileSync(`wordlists/${lang}-common.txt`, 'utf8').split('\n').filter(Boolean);
  const dict = fs.readFileSync(`wordlists/${lang}-dict.txt`, 'utf8').split('\n').filter(Boolean);
  const rank = new Map(common.map((w, i) => [w, i]));
  const rand = rng({ tr: 1907, en: 2024 }[lang] ?? [...lang].reduce((h, c) => h * 31 + c.charCodeAt(0), 7));
  const usedTargets = new Set();
  const usedSeeds = new Set();
  const levels = [];

  for (let world = 0; world < WORLDS; world++) {
    for (let i = 0; i < PER_WORLD; i++) {
      const [size, count, difficulty, hearts, freeHints] = plan(world, i);
      let best = null;
      // Seeds: common words of the wheel size; earlier levels prefer more frequent seeds.
      const seeds = common.filter((w) => w.length === size && !usedSeeds.has(w));
      const window = seeds.slice(0, Math.min(seeds.length, 120 + levels.length * 8));
      for (let attempt = 0; attempt < 400 && window.length; attempt++) {
        const seed = window[Math.floor(rand() * window.length)];
        const pool = counts(seed);
        const formable = common.filter((w) => w.length >= 3 && w.length <= size && canForm(w, pool));
        const fresh = formable.filter((w) => !usedTargets.has(w));
        if (fresh.length < count) continue;
        // Must contain the seed (uses every wheel letter) and a spread of lengths.
        const others = fresh.filter((w) => w !== seed)
          .sort((a, b) => rank.get(a) - rank.get(b))
          .slice(0, count * 3);
        if (!fresh.includes(seed) || others.length < count - 1) continue;
        // Pick the most common words, but keep at least one per length when possible.
        const chosen = [seed];
        for (const w of others) { if (chosen.length >= count) break; chosen.push(w); }
        chosen.sort((a, b) => a.length - b.length || rank.get(a) - rank.get(b));
        let ok = true;
        for (let k = 1; k < chosen.length; k++) if (!shares(chosen[k - 1], chosen[k])) ok = false;
        if (!ok) continue;
        const score = -chosen.reduce((s, w) => s + rank.get(w), 0) + new Set(chosen.map((w) => w.length)).size * 400;
        if (!best || score > best.score) best = { score, seed, chosen };
        if (attempt > 60 && best) break;
      }
      if (!best) throw new Error(`${lang}: no level for world ${world} index ${i}`);
      usedSeeds.add(best.seed);
      best.chosen.forEach((w) => usedTargets.add(w));
      const pool = counts(best.seed);
      const bonus = dict.filter((w) => w.length <= size && canForm(w, pool) && !best.chosen.includes(w)).slice(0, 60);
      // Shuffle wheel letters so the seed word is not spelled out around the wheel.
      const letters = [...best.seed];
      do {
        for (let k = letters.length - 1; k > 0; k--) { const j = Math.floor(rand() * (k + 1)); [letters[k], letters[j]] = [letters[j], letters[k]]; }
      } while (letters.join('') === best.seed && new Set(letters).size > 1);
      levels.push({ id: levels.length + 1, world, difficulty, letters, words: best.chosen, bonus, hearts, freeHints });
    }
  }
  fs.writeFileSync(`src/data/levels-${lang}.json`, JSON.stringify(levels));
  console.log(lang, levels.length, 'levels');
  for (const l of levels.filter((_, k) => k % 6 === 0)) console.log(' ', l.id, l.letters.join(''), l.words.join(' '));
}
const only = process.env.LANGS?.split(',');
for (const lang of LANGS) if (!only || only.includes(lang)) generate(lang);
