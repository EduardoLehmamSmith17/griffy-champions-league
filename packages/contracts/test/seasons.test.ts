import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { parseSeasons } from '../src';

const fixture = JSON.parse(
  readFileSync(new URL('../fixtures/seasons.example.json', import.meta.url), 'utf8'),
) as {
  seasons: Record<string, unknown>[];
} & Record<string, unknown>;

const withSeason = (changes: Record<string, unknown>) => ({
  ...fixture,
  seasons: [{ ...fixture.seasons[0], ...changes }],
});

describe('public seasons contract', () => {
  it('accepts the shared fixture (same file the C# integration test uses)', () => {
    expect(parseSeasons(fixture).seasons[0]?.divisions[0]?.platformMerges[0]?.platforms).toEqual([
      'PS5',
      'PC',
    ]);
  });

  it('never accepts a draft season', () => {
    expect(() => parseSeasons(withSeason({ status: 'Draft' }))).toThrow();
  });

  it('rejects unknown fields', () => {
    expect(() => parseSeasons(withSeason({ isDemo: false }))).toThrow();
  });
});
