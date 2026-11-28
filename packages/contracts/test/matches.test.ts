import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { formatScore, parseMatches, parseStandings } from '../src';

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
