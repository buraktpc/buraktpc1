import { describe, expect, it } from 'vitest';
import { canForm, normalize, upper, sharesLetter } from '../src/core/text';

describe('Turkish text handling', () => {
  it('lower-cases dotted and dotless I correctly', () => {
    expect(normalize('İZİN', 'tr')).toBe('izin');
    expect(normalize('KIRMIZI', 'tr')).toBe('kırmızı');
    expect(normalize('ÇİÇEK', 'tr')).toBe('çiçek');
    expect(normalize('ĞÖŞÜ', 'tr')).toBe('ğöşü');
  });
  it('upper-cases with Turkish rules', () => {
    expect(upper('izin', 'tr')).toBe('İZİN');
    expect(upper('ışık', 'tr')).toBe('IŞIK');
    expect(upper('şöyle', 'tr')).toBe('ŞÖYLE');
  });
  it('strips punctuation, spaces and circumflexes', () => {
    expect(normalize(' Kâr! ', 'tr')).toBe('kar');
    expect(normalize("don't", 'en')).toBe('dont');
    expect(normalize('Café', 'en')).toBe('cafe');
  });
  it('English I stays i', () => {
    expect(normalize('LIFE', 'en')).toBe('life');
    expect(upper('life', 'en')).toBe('LIFE');
  });
  it('canForm respects letter multiplicity', () => {
    expect(canForm('anne', ['a', 'n', 'e', 'n'])).toBe(true);
    expect(canForm('anne', ['a', 'n', 'e'])).toBe(false);
    expect(canForm('ışık', 'kışı')).toBe(true);
    expect(canForm('isik', 'kışı')).toBe(false);
  });
  it('sharesLetter', () => {
    expect(sharesLetter('kar', 'kış')).toBe(true);
    expect(sharesLetter('abc', 'xyz')).toBe(false);
  });
});
