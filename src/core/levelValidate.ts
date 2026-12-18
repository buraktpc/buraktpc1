import { canForm, sharesLetter } from './text';

export interface LevelData {
  id: number;          // 1-based level number inside its language set
  world: number;       // 0..4
  difficulty: 'tutorial' | 'easy' | 'medium' | 'hard';
  letters: string[];   // wheel letters (normalised lower-case)
  words: string[];     // ladder rungs, bottom → top
  bonus: string[];     // other valid dictionary words that can be formed
  hearts: number;      // allowed mistakes
  freeHints: number;
}

/** Returns a list of problems; empty means the level is solvable and well-formed. */
export function validateLevel(l: LevelData, dict?: Set<string>): string[] {
  const errs: string[] = [];
  const tag = `level ${l.id}`;
  if (l.letters.length < 3 || l.letters.length > 7) errs.push(`${tag}: wheel size ${l.letters.length}`);
  if (l.words.length < 2) errs.push(`${tag}: too few words`);
  if (new Set(l.words).size !== l.words.length) errs.push(`${tag}: duplicate words`);
  l.words.forEach((w, i) => {
    if (w.length < 3) errs.push(`${tag}: "${w}" shorter than 3`);
    if (!canForm(w, l.letters)) errs.push(`${tag}: "${w}" cannot be formed from ${l.letters.join('')}`);
    if (dict && !dict.has(w)) errs.push(`${tag}: "${w}" not in dictionary`);
    if (i > 0 && !sharesLetter(l.words[i - 1], w)) errs.push(`${tag}: "${l.words[i - 1]}" and "${w}" share no letter`);
  });
  for (const b of l.bonus) {
    if (!canForm(b, l.letters)) errs.push(`${tag}: bonus "${b}" cannot be formed`);
    if (l.words.includes(b)) errs.push(`${tag}: bonus "${b}" is also a target`);
  }
  if (l.hearts < 1) errs.push(`${tag}: no hearts`);
  return errs;
}
