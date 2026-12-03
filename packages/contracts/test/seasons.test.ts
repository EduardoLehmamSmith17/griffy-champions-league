import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { parseSeasons, seasonModality, squadRuleLines } from '../src';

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

  it('reads real clubs when the modality is absent (MVP 1 data) and accepts Ultimate Team with squad rules', () => {
    expect(seasonModality(parseSeasons(fixture).seasons[0] ?? {})).toBe('RealClubs');
    const squadRules = {
      maxSquadOverall: 85,
      maxPlayersAboveOverall: 3,
      aboveOverall: 88,
      rarity: null,
      league: null,
      nationality: 'Brasil',
      freeText: null,
    };
    const parsed = parseSeasons(withSeason({ modality: 'UltimateTeam', squadRules }));
    expect(seasonModality(parsed.seasons[0] ?? {})).toBe('UltimateTeam');
    expect(parsed.seasons[0]?.squadRules?.maxSquadOverall).toBe(85);
    expect(() => parseSeasons(withSeason({ modality: 'RealClubs' }))).toThrow();
    expect(() => parseSeasons(withSeason({ modality: 'Rush' }))).toThrow();
    expect(squadRuleLines(squadRules)).toEqual([
      'Overall máximo do elenco: 85.',
      'No máximo 3 jogador(es) com overall acima de 88.',
      'Nacionalidade: Brasil.',
    ]);
    expect(squadRuleLines(undefined)[0]).toMatch(/^Elenco livre/);
    expect(() =>
      parseSeasons(withSeason({ modality: 'UltimateTeam', squadRules: { ...squadRules, adminNote: 'x' } })),
    ).toThrow();
  });
});
