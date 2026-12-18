import type { LevelData } from './levelValidate';
import { normalize, type Lang } from './text';

export type SubmitResult =
  | { kind: 'target'; index: number; climbFrom: number; climbTo: number; complete: boolean }
  | { kind: 'bonus'; word: string }
  | { kind: 'already'; index: number }
  | { kind: 'alreadyBonus' }
  | { kind: 'short' }
  | { kind: 'wrong'; heartsLeft: number; failed: boolean };

/**
 * Pure game state for one ladder level (no rendering). Rungs are numbered from
 * the bottom (0) upward. The climber stands on rung `climbed` (-1 = ground) and
 * only advances through contiguous solved rungs, so finding a higher word early
 * "pre-builds" that rung but the climber waits until the gap below is filled.
 */
export class LadderGame {
  readonly words: string[];
  readonly found: boolean[];
  readonly revealed: Set<number>[];
  readonly bonusFound = new Set<string>();
  climbed = -1;
  hearts: number;
  mistakes = 0;
  hintsUsed = 0;
  freeHints: number;
  private readonly bonus: Set<string>;

  constructor(readonly level: LevelData, readonly lang: Lang) {
    this.words = level.words.slice();
    this.found = this.words.map(() => false);
    this.revealed = this.words.map(() => new Set<number>());
    this.hearts = level.hearts;
    this.freeHints = level.freeHints;
    this.bonus = new Set(level.bonus);
  }

  get complete(): boolean { return this.found.every(Boolean); }
  get failed(): boolean { return this.hearts <= 0 && !this.complete; }
  get foundCount(): number { return this.found.filter(Boolean).length; }
  /** Lowest unsolved rung – the one hints act on. */
  get active(): number { return this.found.findIndex((f) => !f); }

  submit(raw: string): SubmitResult {
    const word = normalize(raw, this.lang);
    if (word.length < 3) return { kind: 'short' };
    const index = this.words.indexOf(word);
    if (index >= 0) {
      if (this.found[index]) return { kind: 'already', index };
      return this.solve(index);
    }
    if (this.bonus.has(word)) {
      if (this.bonusFound.has(word)) return { kind: 'alreadyBonus' };
      this.bonusFound.add(word);
      return { kind: 'bonus', word };
    }
    this.mistakes++;
    this.hearts = Math.max(0, this.hearts - 1);
    return { kind: 'wrong', heartsLeft: this.hearts, failed: this.failed };
  }

  private solve(index: number): Extract<SubmitResult, { kind: 'target' }> {
    this.found[index] = true;
    for (let i = 0; i < this.words[index].length; i++) this.revealed[index].add(i);
    const climbFrom = this.climbed;
    while (this.climbed + 1 < this.words.length && this.found[this.climbed + 1]) this.climbed++;
    return { kind: 'target', index, climbFrom, climbTo: this.climbed, complete: this.complete };
  }

  // ---- hints ----------------------------------------------------------
  /** Reveal the next hidden letter (left to right) of the active rung. */
  revealLetter(): { index: number; pos: number; solved?: Extract<SubmitResult, { kind: 'target' }> } | null {
    const index = this.active;
    if (index < 0) return null;
    const w = this.words[index];
    let pos = 0;
    while (this.revealed[index].has(pos)) pos++;
    this.revealed[index].add(pos);
    this.hintsUsed++;
    if (this.revealed[index].size === w.length) return { index, pos, solved: this.solve(index) };
    return { index, pos };
  }

  /**
   * Place a collected joker letter: fills the first hidden slot holding that
   * letter, preferring the active rung, then the rungs above it.
   */
  placeLetter(ch: string): { index: number; pos: number; solved?: Extract<SubmitResult, { kind: 'target' }> } | null {
    const order = this.words.map((_, i) => i).filter((i) => !this.found[i]);
    order.sort((a, b) => (a === this.active ? -1 : b === this.active ? 1 : a - b));
    for (const index of order) {
      const w = this.words[index];
      for (let pos = 0; pos < w.length; pos++) {
        if (w[pos] !== ch || this.revealed[index].has(pos)) continue;
        this.revealed[index].add(pos);
        if (this.revealed[index].size === w.length) return { index, pos, solved: this.solve(index) };
        return { index, pos };
      }
    }
    return null;
  }

  /** Reveal the first letter of the active rung (null if it is already visible). */
  revealFirst(): { index: number; pos: number } | null {
    const index = this.active;
    if (index < 0 || this.revealed[index].has(0)) return null;
    this.revealed[index].add(0);
    this.hintsUsed++;
    return { index, pos: 0 };
  }

  /**
   * Suggest the next correct letter for the active rung: the first letter that is
   * not yet revealed. Returns the wheel slot holding it so the UI can highlight it.
   */
  suggest(): { index: number; pos: number; letter: string; wheelSlot: number } | null {
    const index = this.active;
    if (index < 0) return null;
    const w = this.words[index];
    let pos = 0;
    while (this.revealed[index].has(pos) && pos < w.length) pos++;
    if (pos >= w.length) return null;
    const letter = w[pos];
    this.hintsUsed++;
    return { index, pos, letter, wheelSlot: this.level.letters.indexOf(letter) };
  }

  /** Solve the active rung outright. */
  autoComplete(): Extract<SubmitResult, { kind: 'target' }> | null {
    const index = this.active;
    if (index < 0) return null;
    this.hintsUsed++;
    return this.solve(index);
  }

  addHearts(n: number) { this.hearts += n; }

  /** 3 stars: flawless; 2 stars: ≤2 mistakes and ≤1 hint; otherwise 1. */
  stars(): number {
    if (this.mistakes === 0 && this.hintsUsed === 0) return 3;
    if (this.mistakes <= 2 && this.hintsUsed <= 1) return 2;
    return 1;
  }
}
