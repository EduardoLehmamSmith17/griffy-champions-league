import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { clubsRuleLines, parseSeasons, parseTeams, seasonSchedule } from '../src';

const fixture = JSON.parse(
  readFileSync(new URL('../fixtures/teams.example.json', import.meta.url), 'utf8'),
) as {
  teams: Record<string, unknown>[];
} & Record<string, unknown>;
const seasons = JSON.parse(
  readFileSync(new URL('../fixtures/seasons.example.json', import.meta.url), 'utf8'),
) as {
  seasons: Record<string, unknown>[];
} & Record<string, unknown>;

const withTeam = (changes: Record<string, unknown>) => ({
  ...fixture,
  teams: [{ ...fixture.teams[0], ...changes }],
});

describe('public teams contract (M4)', () => {
  it('accepts the fixture with the squad of each championship', () => {
    const team = parseTeams(fixture).teams[0];
    expect(team?.shortName).toBe('TEX');
    expect(team?.seasons[0]?.roster[0]?.role).toBe('Captain');
  });

  it('rejects unknown fields, demo flags and invalid short names', () => {
    expect(() => parseTeams(withTeam({ isDemo: false }))).toThrow();
    expect(() => parseTeams(withTeam({ shortName: 'tex' }))).toThrow();
    expect(() => parseTeams(withTeam({ crestPath: 'https://evil.example/x.svg' }))).toThrow();
  });
});

describe('season schedule and clubs rules (M3/M4)', () => {
  const season = seasons.seasons[0];

  it('defaults to a long event when the schedule is absent (MVP 1 data)', () => {
    const parsed = parseSeasons(seasons).seasons[0];
    expect(seasonSchedule(parsed ?? {}).eventType).toBe('MultiDay');
    expect(seasonSchedule(parsed ?? {}).toleranceMinutes).toBe(5);
  });

  it('accepts a short tournament with clubs rules and describes them', () => {
    const clubsRules = {
      minOnField: 5,
      minRoster: 6,
      maxRoster: 11,
      goalkeeperRequired: true,
      transferWindowStart: '2026-12-10',
      transferWindowEnd: '2026-12-12',
    };
    const schedule = {
      eventType: 'ShortTournament',
      toleranceMinutes: 10,
      maxIntervalMinutes: 10,
      matchMinutes: 20,
      rosterDeadlineHours: 2,
    };
    const parsed = parseSeasons({
      ...seasons,
      seasons: [{ ...season, modality: 'Clubs', schedule, clubsRules }],
    }).seasons[0];
    expect(parsed?.schedule?.eventType).toBe('ShortTournament');
    expect(clubsRuleLines(parsed?.clubsRules)).toContain(
      'Janela de transferências: 10/12/2026 a 12/12/2026.',
    );
    expect(() =>
      parseSeasons({
        ...seasons,
        seasons: [{ ...season, schedule: { ...schedule, toleranceMinutes: 500 } }],
      }),
    ).toThrow();
  });
});
