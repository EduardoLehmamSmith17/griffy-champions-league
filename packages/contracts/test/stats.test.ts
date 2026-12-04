import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { formatStatMatch, highlightCards, parseDashboard, parseStats } from '../src';

const read = (name: string) =>
  JSON.parse(readFileSync(new URL(`../fixtures/${name}`, import.meta.url), 'utf8')) as Record<
    string,
    unknown
  >;

describe('public stats contract', () => {
  it('accepts the shared fixture', () => {
    const stats = parseStats(read('stats.example.json'));
    const player = stats.seasons[0]?.players[0];
    expect(player?.pointsPercentage).toBe(100);
    expect(player?.biggestWin && formatStatMatch(player.biggestWin)).toBe('2 x 1');
  });

  it('keeps each category apart with its Griffy Rating and the matches behind it (E6)', () => {
    const stats = parseStats(read('stats.example.json'));
    const category = stats.categories?.[0];
    expect(category?.modality).toBe('RealClubs');
    expect(category?.ratings.map((r) => r.rating)).toEqual([1516, 1484]);
    expect(category?.ratings[0]?.history[0]?.matchId).toBe('0196f3a0-0000-7000-8000-000000000101');
    const fixture = read('stats.example.json') as { categories: Record<string, unknown>[] };
    expect(() =>
      parseStats({ ...fixture, categories: [{ ...fixture.categories[0], modality: 'Mixed' }] }),
    ).toThrow();
    expect(() => parseStats({ ...fixture, categories: [{ ...fixture.categories[0], secret: 1 }] })).toThrow();
  });

  it('rejects unknown fields (nothing private sneaks in)', () => {
    const fixture = read('stats.example.json');
    expect(() => parseStats({ ...fixture, adminNotes: 'x' })).toThrow();
  });

  it('accepts the optional individual block of a Clubs championship (D17)', () => {
    const fixture = read('stats.example.json') as { seasons: Record<string, unknown>[] };
    const id = '0193a000-0000-7000-8000-0000000000e1';
    const individual = {
      players: [{ participantId: id, teamId: id, matches: 1, goals: 2, assists: 0, manOfTheMatch: 1 }],
      goalkeepers: [{ participantId: id, teamId: id, matches: 1, goalsConceded: 0, average: 0 }],
      allStars: { source: 'auto', players: [{ participantId: id, position: 'Forward' }] },
    };
    const season = { ...fixture.seasons[0], individual };
    const clubsCareer = [
      { participantId: id, championships: 1, matches: 1, goals: 2, assists: 0, manOfTheMatch: 1 },
    ];
    const stats = parseStats({ ...fixture, seasons: [season], clubsCareer });
    expect(stats.seasons[0]?.individual?.players[0]?.goals).toBe(2);
    expect(() =>
      parseStats({ ...fixture, seasons: [{ ...season, individual: { ...individual, privateNote: 'x' } }] }),
    ).toThrow();
    expect(() =>
      parseStats({
        ...fixture,
        seasons: [{ ...season, individual: { ...individual, allStars: { source: 'captain', players: [] } } }],
      }),
    ).toThrow();
  });

  it('highlight cards point to existing highlight fields', () => {
    const highlights = parseStats(read('stats.example.json')).seasons[0]?.highlights;
    for (const card of highlightCards) expect(highlights).toHaveProperty(card.key);
  });
});

describe('public dashboard contract', () => {
  it('accepts the shared fixture', () => {
    expect(parseDashboard(read('dashboard.example.json')).announcements[0]?.title).toBe('Rodada 2 liberada');
  });

  it('accepts no current season (empty state)', () => {
    expect(
      parseDashboard({ ...read('dashboard.example.json'), currentSeason: null }).currentSeason,
    ).toBeNull();
  });
});
