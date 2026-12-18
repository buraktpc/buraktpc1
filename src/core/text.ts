// Language-aware text helpers shared by the game and the build scripts.
// Every language defines its puzzle alphabet. Letters outside it are reduced
// to their base letter (é → e, â → a) when that base is in the alphabet,
// otherwise dropped. Letters that are distinct in a language (Turkish ı/ş,
// German ä/ö/ü, Spanish ñ, Polish ł/ą…) are kept as their own wheel letters.
export type Lang = 'tr' | 'en' | 'de' | 'es' | 'fr' | 'it' | 'pt' | 'nl' | 'pl';
export const LANGS: Lang[] = ['tr', 'en', 'de', 'es', 'fr', 'it', 'pt', 'nl', 'pl'];

export const LANG_INFO: Record<Lang, { name: string; locale: string; flag: string }> = {
  tr: { name: 'Türkçe', locale: 'tr-TR', flag: '🇹🇷' },
  en: { name: 'English', locale: 'en-US', flag: '🇬🇧' },
  de: { name: 'Deutsch', locale: 'de-DE', flag: '🇩🇪' },
  es: { name: 'Español', locale: 'es-ES', flag: '🇪🇸' },
  fr: { name: 'Français', locale: 'fr-FR', flag: '🇫🇷' },
  it: { name: 'Italiano', locale: 'it-IT', flag: '🇮🇹' },
  pt: { name: 'Português', locale: 'pt-PT', flag: '🇵🇹' },
  nl: { name: 'Nederlands', locale: 'nl-NL', flag: '🇳🇱' },
  pl: { name: 'Polski', locale: 'pl-PL', flag: '🇵🇱' },
};

const LATIN = 'abcdefghijklmnopqrstuvwxyz';
export const ALPHABET: Record<Lang, string> = {
  tr: 'abcçdefgğhıijklmnoöprsştuüvyz',
  en: LATIN,
  de: LATIN + 'äöü',
  es: LATIN + 'ñ',
  fr: LATIN,
  it: LATIN,
  pt: LATIN,
  nl: LATIN,
  pl: LATIN + 'ąćęłńóśźż',
};

/** Lower-case, strip punctuation/whitespace and reduce accents to the language's alphabet. */
export function normalize(input: string, lang: Lang): string {
  const allowed = ALPHABET[lang];
  const s = input.normalize('NFC').toLocaleLowerCase(LANG_INFO[lang].locale);
  let out = '';
  for (const c of s) {
    if (allowed.includes(c)) { out += c; continue; }
    const base = c.normalize('NFD').replace(/[\u0300-\u036f]/g, '');
    if (base.length === 1 && allowed.includes(base)) out += base;
  }
  return out;
}

export function upper(s: string, lang: Lang): string {
  return s.toLocaleUpperCase(LANG_INFO[lang].locale);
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
