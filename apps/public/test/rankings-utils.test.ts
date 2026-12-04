import { describe, expect, it } from 'vitest';
import type { PublicMatch, PublicPlayerStats, PublicRating, PublicSeason } from '@griffy/contracts';
import { formatValue, matchesBehind, rankPlayers, rankRatings, scopeSeasons } from '../src/rankings-utils';

const id = (n: number) => `00000000-0000-4000-8000-${String(n).padStart(12, '0')}`;

function player(n: number, changes: Partial<PublicPlayerStats> = {}): PublicPlayerStats {
  return {
    participantId: id(n),
    played: 4,
    wins: 2,
    draws: 1,
    losses: 1,
    goalsFor: 6,
    goalsAgainst: 4,
    goalDifference: 2,
    points: 7,
    possiblePoints: 12,
    pointsPercentage: 58.3,
    longestWinStreak: 1,
    longestUnbeatenStreak: 2,
    longestWinlessStreak: 1,
    recentForm: [],
    biggestWin: null,
    biggestLoss: null,
    ...changes,
  };
}

const season = (n: number, changes: Record<string, unknown>) =>
  ({ id: id(n), gameVersion: 'EA SPORTS FC 26', category: 'Main', ...changes }) as unknown as PublicSeason;

describe('rankings (E6)', () => {
  it('normalized metrics need the minimum of matches; absolute ones do not', () => {
    const players = [
      player(1, { played: 2, pointsPercentage: 100, wins: 2 }),
      player(2),
      player(3, { wins: 3 }),
    ];
    expect(rankPlayers(players, 'pointsPercentage', 3).map((r) => r.participantId)).toEqual([id(2), id(3)]);
    expect(rankPlayers(players, 'wins', 3).map((r) => r.participantId)).toEqual([id(3), id(2), id(1)]); // equal wins: more matches first
  });

  it('shares positions on equal values and ranks fewer conceded first', () => {
    const players = [player(1, { goalsAgainst: 8 }), player(2), player(3)];
    expect(rankPlayers(players, 'goalsAgainstPerMatch', 0).map((r) => [r.participantId, r.position])).toEqual(
      [
        [id(2), 1],
        [id(3), 1],
        [id(1), 3],
      ],
    );
    expect(formatValue('goalsAgainstPerMatch', 1)).toBe('1,00');
  });

  it('ranks the Griffy Rating with the same minimum', () => {
    const r = (n: number, rating: number, played: number): PublicRating => ({
      participantId: id(n),
      rating,
      played,
      wins: 0,
      draws: 0,
      losses: 0,
      history: [],
    });
    expect(rankRatings([r(1, 1600, 1), r(2, 1520, 5), r(3, 1480, 5)], 3).map((x) => x.value)).toEqual([
      1520, 1480,
    ]);
  });

  it('never mixes categories and leaves friendlies out of the consolidated levels', () => {
    const seasons = [
      season(10, {}),
      season(11, { modality: 'UltimateTeam' }),
      season(12, { category: 'Friendly' }),
      season(13, { gameVersion: 'EA SPORTS FC 27' }),
    ];
    const ids = (list: PublicSeason[]) => list.map((s) => s.id);
    expect(ids(scopeSeasons(seasons, [], 'RealClubs', { level: 'career', key: null }))).toEqual([
      id(10),
      id(13),
    ]);
    expect(ids(scopeSeasons(seasons, [], 'UltimateTeam', { level: 'career', key: null }))).toEqual([id(11)]);
    expect(ids(scopeSeasons(seasons, [], 'RealClubs', { level: 'version', key: 'EA SPORTS FC 27' }))).toEqual(
      [id(13)],
    );
    expect(ids(scopeSeasons(seasons, [], 'RealClubs', { level: 'competition', key: id(12) }))).toEqual([
      id(12),
    ]);
  });

  it('lists only the official matches behind a number', () => {
    const base = {
      seasonId: id(10),
      divisionId: id(20),
      stage: 'League' as const,
      group: null,
      round: 1,
      leg: 1,
      deadline: null,
      homeId: id(1),
      awayId: id(2),
      homeGoals: 1,
      awayGoals: 0,
      shootoutWinnerId: null,
      walkoverWinnerId: null,
      tieId: null,
      roundName: null,
      history: [],
    } satisfies Omit<PublicMatch, 'id' | 'state'>;
    const matches: PublicMatch[] = [
      { ...base, id: id(100), state: 'Confirmed' },
      { ...base, id: id(101), state: 'Voided' },
      { ...base, id: id(102), state: 'Scheduled' },
      { ...base, id: id(103), state: 'Walkover', seasonId: id(99) },
    ];
    expect(matchesBehind(matches, new Set([id(10)]), id(1)).map((m) => m.id)).toEqual([id(100)]);
  });
});
