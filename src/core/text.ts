// Language-aware text helpers. Turkish needs locale-specific casing:
// i ↔ İ and ı ↔ I, plus Ç Ğ Ö Ş Ü. All game logic works on lower-case,
// normalised words; display uses upper().
export type Lang = 'tr' | 'en';
export const LANGS: Lang[] = ['tr', 'en'];
const LOCALE: Record<Lang, string> = { tr: 'tr-TR', en: 'en-US' };

export const ALPHABET: Record<Lang, string> = {
  tr: 'abcçdefgğhıijklmnoöprsştuüvyz',
  en: 'abcdefghijklmnopqrstuvwxyz',
};

/** Lower-case, strip punctuation/whitespace and circumflexes. */
export function normalize(input: string, lang: Lang): string {
  let s = input.normalize('NFC').toLocaleLowerCase(LOCALE[lang]);
  s = s.replace(/â/g, 'a').replace(/î/g, 'i').replace(/û/g, 'u');
  if (lang === 'en') s = s.normalize('NFD').replace(/[\u0300-\u036f]/g, '');
  const allowed = ALPHABET[lang];
  return [...s].filter((c) => allowed.includes(c)).join('');
}

export function upper(s: string, lang: Lang): string {
  return s.toLocaleUpperCase(LOCALE[lang]);
}

/** Count letters into a multiset. */
export function letterCounts(word: string): Map<string, number> {
  const m = new Map<string, number>();
  for (const c of word) m.set(c, (m.get(c) ?? 0) + 1);
  return m;
}

/** Can `word` be spelled using the multiset of `letters` (each used at most once)? */
export function canForm(word: string, letters: string[] | string): boolean {
  const pool = letterCounts(Array.isArray(letters) ? letters.join('') : letters);
  for (const c of word) {
    const n = pool.get(c) ?? 0;
    if (n <= 0) return false;
    pool.set(c, n - 1);
  }
  return true;
}

export function sharesLetter(a: string, b: string): boolean {
  for (const c of a) if (b.includes(c)) return true;
  return false;
}
