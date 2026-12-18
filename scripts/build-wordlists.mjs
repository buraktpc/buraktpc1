// Builds the word lists used by the level generator.
//   node scripts/build-wordlists.mjs <sourceDir>
// sourceDir must contain:
//   tr_50k.txt, en_50k.txt  – OpenSubtitles frequency lists (hermitdave/FrequencyWords, CC-BY-SA)
//   tdk.txt                 – Turkish dictionary headword list (CanNuhlar/Turkce-Kelime-Listesi)
// English dictionary words come from the npm package `wordlist-english` (SCOWL).
// Output: wordlists/<lang>-dict.txt (accepted words) and wordlists/<lang>-common.txt
// (frequent dictionary words that may become ladder targets), ordered by frequency.
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
import { BLOCK } from './blocklist.mjs';

const require = createRequire(import.meta.url);
const src = process.argv[2];
if (!src) throw new Error('usage: build-wordlists.mjs <sourceDir>');
const ALPHA = { tr: /^[abcçdefgğhıijklmnoöprsştuüvyz]+$/, en: /^[a-z]+$/ };
const MIN = 3, MAX = 7;
const lower = (w, lang) => w.toLocaleLowerCase(lang === 'tr' ? 'tr-TR' : 'en-US')
  .replace(/â/g, 'a').replace(/î/g, 'i').replace(/û/g, 'u');

function freq(file, lang) {
  const out = new Map();
  for (const line of fs.readFileSync(path.join(src, file), 'utf8').split('\n')) {
    const [w, n] = line.trim().split(' ');
    if (!w) continue;
    const lw = lower(w, lang);
    if (!out.has(lw)) out.set(lw, Number(n));
  }
  return out;
}

function build(lang, dictWords, freqMap, commonLimit) {
  const block = new Set(BLOCK[lang]);
  const ok = (w) => w.length >= MIN && w.length <= MAX && ALPHA[lang].test(w) && !block.has(w);
  const dict = new Set([...dictWords].map((w) => lower(w, lang)).filter(ok));
  const ranked = [...freqMap.entries()].filter(([w]) => dict.has(w)).sort((a, b) => b[1] - a[1]);
  const common = ranked.slice(0, commonLimit).map(([w]) => w);
  fs.mkdirSync('wordlists', { recursive: true });
  fs.writeFileSync(`wordlists/${lang}-dict.txt`, [...dict].sort().join('\n') + '\n');
  fs.writeFileSync(`wordlists/${lang}-common.txt`, common.join('\n') + '\n');
  console.log(lang, 'dict', dict.size, 'common', common.length);
}

// Turkish: dictionary headwords that are single words.
const tdk = fs.readFileSync(path.join(src, 'tdk.txt'), 'utf8').split('\n').map((l) => l.trim()).filter((l) => l && !l.includes(' '));
build('tr', tdk, freq('tr_50k.txt', 'tr'), 2600);

// English: SCOWL common sizes (10–50), lower-case only (drops proper nouns).
const en = [];
for (const size of [10, 20, 35, 40, 50]) en.push(...require(`wordlist-english/english-words-${size}.json`));
build('en', en.filter((w) => /^[a-z]+$/.test(w)), freq('en_50k.txt', 'en'), 3500);
