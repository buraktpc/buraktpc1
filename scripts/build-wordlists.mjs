// Builds the word lists used by the level generator.
//   node scripts/build-wordlists.mjs <sourceDir> <hunspellDir>
// sourceDir:   <lang>_50k.txt OpenSubtitles frequency lists (hermitdave/FrequencyWords, CC-BY-SA)
//              and tdk.txt (Turkish headwords, CanNuhlar/Turkce-Kelime-Listesi)
// hunspellDir: node_modules folder holding dictionary-<lang> packages (wooorm/dictionaries)
// English dictionary words come from the npm package `wordlist-english` (SCOWL).
// Output: wordlists/<lang>-dict.txt (accepted words) and wordlists/<lang>-common.txt
// (frequent dictionary words that may become ladder targets), ordered by frequency.
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
import { BLOCK } from './blocklist.mjs';
import { normalize, ALPHABET } from '../src/core/text.ts';

const require = createRequire(import.meta.url);
const [src, hunspell] = process.argv.slice(2);
if (!src) throw new Error('usage: build-wordlists.mjs <sourceDir> [hunspellDir]');
const MIN = 3, MAX = 7;
const only = process.env.LANGS?.split(',');

/** Normalised form, or null when the word has letters outside the alphabet (ß, œ, ', -). */
function clean(w, lang) {
  const raw = w.trim();
  if (!raw || /[\s'’\-.\d]/.test(raw)) return null;
  const n = normalize(raw, lang);
  return [...n].length === [...raw].length ? n : null;
}

function freq(file, lang) {
  const out = new Map();
  for (const line of fs.readFileSync(path.join(src, file), 'utf8').split('\n')) {
    const [w, n] = line.trim().split(' ');
    const lw = w && clean(w, lang);
    if (lw && !out.has(lw)) out.set(lw, Number(n));
  }
  return out;
}

function build(lang, dictWords, freqMap, commonLimit) {
  const block = new Set(BLOCK[lang].map((b) => normalize(b, lang)));
  const ok = (w) => w && w.length >= MIN && w.length <= MAX && !block.has(w) && [...w].every((c) => ALPHABET[lang].includes(c));
  const dict = new Set();
  for (const w of dictWords) { const c = clean(w, lang); if (ok(c)) dict.add(c); }
  const ranked = [...freqMap.entries()].filter(([w]) => dict.has(w)).sort((a, b) => b[1] - a[1]);
  const common = ranked.slice(0, commonLimit).map(([w]) => w);
  fs.mkdirSync('wordlists', { recursive: true });
  fs.writeFileSync(`wordlists/${lang}-dict.txt`, [...dict].sort().join('\n') + '\n');
  fs.writeFileSync(`wordlists/${lang}-common.txt`, common.join('\n') + '\n');
  console.log(lang, 'dict', dict.size, 'common', common.length);
}

/** Hunspell .dic stems. Capitalised entries are proper nouns except in German (nouns). */
function hunspellWords(lang) {
  const file = path.join(hunspell, `dictionary-${lang === 'pt' ? 'pt-pt' : lang}`, 'index.dic');
  const lines = fs.readFileSync(file, 'utf8').split('\n').slice(1);
  const out = [];
  for (const l of lines) {
    const w = l.split('/')[0].trim();
    if (!w || l.startsWith('\t')) continue;
    const cap = w[0] !== w[0].toLowerCase();
    if (cap && lang !== 'de') continue;
    if (cap && w.length > 1 && w === w.toUpperCase()) continue; // acronyms
    out.push(w);
  }
  return out;
}

const want = (l) => !only || only.includes(l);
if (want('tr')) {
  const tdk = fs.readFileSync(path.join(src, 'tdk.txt'), 'utf8').split('\n').map((l) => l.trim()).filter((l) => l && !l.includes(' '));
  build('tr', tdk, freq('tr_50k.txt', 'tr'), 2600);
}
if (want('en')) {
  const en = [];
  for (const size of [10, 20, 35, 40, 50]) en.push(...require(`wordlist-english/english-words-${size}.json`));
  build('en', en.filter((w) => /^[a-z]+$/.test(w)), freq('en_50k.txt', 'en'), 3500);
}
for (const lang of ['de', 'es', 'fr', 'it', 'pt', 'nl', 'pl']) {
  if (!want(lang) || !hunspell) continue;
  build(lang, hunspellWords(lang), freq(`${lang}_50k.txt`, lang), 3200);
}
