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
  it('accepts an optional prize and rejects negative amounts', () => {
    const division = (fixture.seasons[0] as { divisions: Record<string, unknown>[] }).divisions[0];
    const prize = {
      entryFeeCents: 1000,
      totalCents: 8000,
      championCents: 4000,
      runnerUpCents: 2400,
      administrationCents: 1600,
    };
    const parsed = parseSeasons(withSeason({ divisions: [{ ...division, prize }] }));
    expect(parsed.seasons[0]?.divisions[0]?.prize?.championCents).toBe(4000);
    expect(() =>
      parseSeasons(withSeason({ divisions: [{ ...division, prize: { ...prize, totalCents: -1 } }] })),
    ).toThrow();
  });
});
