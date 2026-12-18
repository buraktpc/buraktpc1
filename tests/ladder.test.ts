import { describe, expect, it } from 'vitest';
import { LadderGame } from '../src/core/ladder';
import type { LevelData } from '../src/core/levelValidate';

const L: LevelData = { id: 1, world: 0, difficulty: 'easy', letters: ['k', 'a', 'r', 'i', 'm'], words: ['kar', 'kim', 'kira'], bonus: ['ark', 'ama'], hearts: 3, freeHints: 2 };

describe('LadderGame', () => {
  it('accepts target words in any case, climbs only through contiguous rungs', () => {
    const g = new LadderGame(L, 'tr');
    let r = g.submit('KİM'); // rung 1 first – no climb yet
    expect(r).toMatchObject({ kind: 'target', index: 1, climbFrom: -1, climbTo: -1 });
    expect(g.climbed).toBe(-1);
    r = g.submit('kar');      // fills rung 0 → climbs to 1
    expect(r).toMatchObject({ kind: 'target', index: 0, climbFrom: -1, climbTo: 1, complete: false });
    r = g.submit('Kira');
    expect(r).toMatchObject({ kind: 'target', index: 2, climbTo: 2, complete: true });
    expect(g.complete).toBe(true);
    expect(g.stars()).toBe(3);
  });

  it('joker letters fill the first matching empty slot and can solve a word', () => {
    const g = new LadderGame(L, 'tr');
    expect(g.placeLetter('i')).toMatchObject({ index: 1, pos: 1 }); // active rung 0 has no i → rung 1
    expect(g.placeLetter('k')).toMatchObject({ index: 0, pos: 0 }); // active rung first
    expect(g.placeLetter('z')).toBeNull();
    g.placeLetter('a');
    const r = g.placeLetter('r');
    expect(r?.solved).toMatchObject({ kind: 'target', index: 0, climbTo: 0 });
  });

  it('wrong words cost a heart, bonus and repeats do not', () => {
    const g = new LadderGame(L, 'tr');
    expect(g.submit('ark').kind).toBe('bonus');
    expect(g.submit('ark').kind).toBe('alreadyBonus');
    expect(g.submit('ka').kind).toBe('short');
    g.submit('kar');
    expect(g.submit('kar').kind).toBe('already');
    expect(g.hearts).toBe(3);
    expect(g.submit('zzz')).toMatchObject({ kind: 'wrong', heartsLeft: 2, failed: false });
    g.submit('mmm');
    expect(g.submit('rrr')).toMatchObject({ kind: 'wrong', heartsLeft: 0, failed: true });
    expect(g.failed).toBe(true);
    g.addHearts(1);
    expect(g.failed).toBe(false);
  });

  it('hints reveal correct letters of the active rung and can solve it', () => {
    const g = new LadderGame(L, 'tr');
    expect(g.revealFirst()).toEqual({ index: 0, pos: 0 });
    expect(g.revealFirst()).toBeNull();
    const s = g.suggest()!;
    expect(s.letter).toBe('a');
    expect(L.letters[s.wheelSlot]).toBe('a');
    expect(g.revealLetter()).toEqual({ index: 0, pos: 1 });
    const last = g.revealLetter()!;
    expect(last.solved?.kind).toBe('target');
    expect(g.found[0]).toBe(true);
    expect(g.climbed).toBe(0);
    const auto = g.autoComplete()!;
    expect(auto.index).toBe(1);
    expect(g.stars()).toBe(1);
  });
});
