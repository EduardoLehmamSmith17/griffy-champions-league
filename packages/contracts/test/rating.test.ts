import { readdirSync, readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { GRIFFY_RATING, griffyRating, type RatingMatch, type RatingResult } from '../src';

interface Vector {
  name: string;
  initial: number;
  k: number;
  matches: RatingMatch[];
  expected: RatingResult[];
}

const dir = new URL('../test-vectors/rating/', import.meta.url);
const vectors: Vector[] = readdirSync(dir)
  .filter((f) => f.endsWith('.json'))
  .map((f) => JSON.parse(readFileSync(new URL(f, dir), 'utf8')) as Vector);

describe('Griffy Rating reproduces the C# implementation', () => {
  it('has vectors to check', () => expect(vectors.length).toBeGreaterThanOrEqual(1));

  it.each(vectors.map((v) => [v.name, v] as const))('%s: same ratings in the same order', (_, v) => {
    expect([v.initial, v.k]).toEqual([GRIFFY_RATING.initial, GRIFFY_RATING.k]);
    const result = griffyRating(v.matches);
    expect(result.map((r) => r.participantId)).toEqual(v.expected.map((e) => e.participantId));
    result.forEach((r, i) => {
      const e = v.expected[i];
      if (!e) throw new Error('missing expected entry');
      expect(r.rating).toBeCloseTo(e.rating, 6);
      expect([r.played, r.wins, r.draws, r.losses]).toEqual([e.played, e.wins, e.draws, e.losses]);
    });
  });

  it('ignores the input order', () => {
    const v = vectors[0];
    if (!v) throw new Error('no vector');
    expect(griffyRating([...v.matches].reverse())).toEqual(griffyRating(v.matches));
  });
});
