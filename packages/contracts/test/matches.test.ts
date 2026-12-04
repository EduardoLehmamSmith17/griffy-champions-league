import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { formatScore, legLabel, parseMatches, parseStandings, restingInRound, scoreParts } from '../src';

const read = (name: string) =>
  JSON.parse(readFileSync(new URL(`../fixtures/${name}`, import.meta.url), 'utf8')) as {
    matches: Record<string, unknown>[];
  } & Record<string, unknown>;

describe('public matches contract', () => {
  it('accepts the shared fixture with its public correction history', () => {
    const data = parseMatches(read('matches.example.json'));
    expect(data.matches[0]?.history.map((e) => e.type)).toEqual(['Confirmed', 'Corrected']);
    const [first] = data.matches;
    if (!first) throw new Error('fixture needs a match');
    expect(formatScore(first)).toBe('2 x 1');
  });

  it('never accepts private notes or evidence', () => {
    const fixture = read('matches.example.json');
    const [match] = fixture.matches;
    if (!match) throw new Error('fixture needs a match');
    expect(() => parseMatches({ ...fixture, matches: [{ ...match, evidence: [] }] })).toThrow();
    const history = (match.history as Record<string, unknown>[]).map((e) => ({ ...e, privateNote: 'x' }));
    expect(() => parseMatches({ ...fixture, matches: [{ ...match, history }] })).toThrow();
  });

  it('formats a shootout without counting it as a goal', () => {
    const homeId = '0193a000-0000-7000-8000-0000000000aa';
    expect(formatScore({ homeGoals: 1, awayGoals: 1, shootoutWinnerId: homeId, homeId })).toBe(
      '1 x 1 (pên. mandante)',
    );
  });
});

describe('public standings contract', () => {
  it('accepts the shared fixture', () => {
    expect(parseStandings(read('standings.example.json')).tables[0]?.rows[0]?.points).toBe(3);
  });
});

describe('resting player per round (DP-28)', () => {
  const m = (round: number, group: string | null, homeId: string, awayId: string, stage = 'League') => ({
    stage,
    round,
    group,
    homeId,
    awayId,
  });

  it('lists who rests in each round of an odd group and ignores the knockout', () => {
    const games = [
      m(1, 'A', 'a', 'b'),
      m(2, 'A', 'a', 'c'),
      m(3, 'A', 'b', 'c'),
      m(1, 'B', 'd', 'e'),
      m(1, null, 'a', 'd', 'Knockout'),
    ];
    expect(restingInRound(games, 1)).toEqual(['c']);
    expect(restingInRound(games, 2)).toEqual(['b', 'd', 'e']);
  });

  it('is empty when everyone plays', () => {
    expect(restingInRound([m(1, null, 'a', 'b'), m(1, null, 'c', 'd')], 1)).toEqual([]);
  });
});

describe('legLabel', () => {
  const first = { tieId: 'qf1', leg: 1 };
  const second = { tieId: 'qf1', leg: 2 };
  const single = { tieId: 'f1', leg: 1 };
  it('names both legs of a two-legged tie and nothing for single matches', () => {
    const all = [first, second, single, { tieId: null, leg: 2 }];
    expect(legLabel(first, all)).toBe('Ida');
    expect(legLabel(second, all)).toBe('Volta');
    expect(legLabel(single, all)).toBeNull();
    expect(legLabel({ tieId: null, leg: 2 }, all)).toBeNull();
  });
});

describe('scoreParts', () => {
  it('keeps the shoot-out out of the score line', () => {
    expect(scoreParts({ homeGoals: 2, awayGoals: 2, shootoutWinnerId: 'h', homeId: 'h' })).toEqual({
      score: '2 x 2',
      shootout: 'Pênaltis: mandante',
    });
    expect(
      scoreParts({ homeGoals: 1, awayGoals: 0, shootoutWinnerId: null, homeId: 'h' }).shootout,
    ).toBeNull();
  });
});
