import { describe, expect, it } from 'vitest';
import { extractScoreCandidates, normalizeDigits, type OcrWord } from './parse-score';

const word = (text: string, x0: number, y0: number, size: number, confidence = 90): OcrWord => ({
  text,
  confidence,
  bbox: { x0, y0, x1: x0 + size / 2, y1: y0 + size },
});

describe('score parsing from OCR output', () => {
  it('reads an explicit "2 - 1" pattern', () => {
    const result = extractScoreCandidates('FINAL\nATL 2 - 1 GRI\n', [
      word('2', 100, 50, 80),
      word('1', 300, 50, 80),
    ]);
    expect(result[0]).toMatchObject({ home: 2, away: 1 });
  });

  it('pairs the two biggest numbers on the same line, left is home', () => {
    const words = [
      word('3', 400, 100, 120),
      word('0', 100, 100, 118),
      word('45', 50, 400, 20),
      word('90', 600, 400, 20),
    ];
    const result = extractScoreCandidates('0 3\n45 90', words);
    expect(result[0]).toMatchObject({ home: 0, away: 3, source: 'digits' });
  });

  it('fixes common confusions (O → 0, l → 1)', () => {
    expect(normalizeDigits('O - l')).toBe('0 - 1');
    expect(extractScoreCandidates('O:l', [])[0]).toMatchObject({ home: 0, away: 1 });
  });

  it('ignores impossible scores and returns nothing for noise', () => {
    expect(extractScoreCandidates('2026-11-28 99 - 120', [])).toEqual([]);
    expect(extractScoreCandidates('', [])).toEqual([]);
  });

  it('keeps one suggestion per score, best confidence first', () => {
    const words = [word('2', 100, 50, 80, 95), word('1', 300, 50, 80, 95)];
    const result = extractScoreCandidates('2-1\n2 - 1', words);
    expect(result.filter((c) => c.home === 2 && c.away === 1)).toHaveLength(1);
  });
});
