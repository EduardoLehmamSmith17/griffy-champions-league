import { describe, expect, it } from 'vitest';
import type { PublicMatch } from '@griffy/contracts';
import {
  agenda,
  eventPeriod,
  eventStatus,
  matchesOfDay,
  nextMatchOf,
  opponentOf,
  orderedCompetitions,
  roleLabel,
  saoPauloDay,
} from '../src/event-utils';

const id = (n: number) => `00000000-0000-4000-8000-${String(n).padStart(12, '0')}`;

function match(n: number, changes: Partial<PublicMatch> = {}): PublicMatch {
  return {
    id: id(n),
    seasonId: id(900),
    divisionId: id(901),
    stage: 'League',
    group: null,
    round: n,
    leg: 1,
    deadline: null,
    homeId: id(1),
    awayId: id(2),
    state: 'Scheduled',
    homeGoals: null,
    awayGoals: null,
    shootoutWinnerId: null,
    walkoverWinnerId: null,
    tieId: null,
    roundName: null,
    history: [],
    ...changes,
  };
}

describe('event helpers (E5)', () => {
  it('derives the event status from its competitions', () => {
    expect(eventStatus([{ status: 'Finished' }, { status: 'InProgress' }])).toBe('live');
    expect(eventStatus([{ status: 'Finished' }, { status: 'Draw' }])).toBe('registration');
    expect(eventStatus([{ status: 'Finished' }])).toBe('finished');
  });

  it('uses São Paulo days for kick-offs and deadlines for the period', () => {
    expect(saoPauloDay(new Date('2026-12-04T02:30:00Z'))).toBe('2026-12-03'); // 23:30 in São Paulo
    const period = eventPeriod([
      match(1, { deadline: '2026-12-10' }),
      match(2, { scheduledAt: '2026-12-05T22:00:00Z' }),
      match(3),
    ]);
    expect(period).toEqual({ from: '2026-12-05', to: '2026-12-10' });
    expect(eventPeriod([match(1)])).toBeNull();
  });

  it('builds the unified agenda and the matches of the day', () => {
    const later = match(1, { scheduledAt: '2026-12-06T22:00:00Z' });
    const sooner = match(2, { scheduledAt: '2026-12-05T22:00:00Z' });
    const played = match(3, { state: 'Confirmed', homeGoals: 2, awayGoals: 1, deadline: '2026-12-01' });
    const voided = match(4, { state: 'Voided' });
    const { upcoming, recent } = agenda([later, sooner, played, voided]);
    expect(upcoming.map((m) => m.id)).toEqual([sooner.id, later.id]);
    expect(recent.map((m) => m.id)).toEqual([played.id]);
    expect(matchesOfDay([later, sooner], new Date('2026-12-05T15:00:00Z')).map((m) => m.id)).toEqual([
      sooner.id,
    ]);
  });

  it('finds the next opponent of a competitor across competitions', () => {
    const a = match(1, { scheduledAt: '2026-12-07T22:00:00Z' });
    const b = match(2, {
      scheduledAt: '2026-12-06T22:00:00Z',
      seasonId: id(800),
      homeId: id(3),
      awayId: id(1),
    });
    const next = nextMatchOf([a, b], id(1));
    expect(next?.id).toBe(b.id);
    expect(next ? opponentOf(next, id(1)) : null).toBe(id(3));
    expect(nextMatchOf([a, b], id(9))).toBeNull();
  });

  it('labels and orders the competitions of an event', () => {
    const event = {
      id: id(1),
      name: 'Liga',
      description: null,
      kind: 'Divisions' as const,
      promotion: 1,
      relegation: 1,
      final: null,
      competitions: [
        { seasonId: id(3), role: 'Final' as const, level: null },
        { seasonId: id(2), role: 'Division' as const, level: 2 },
        { seasonId: id(1), role: 'Division' as const, level: 1 },
      ],
    };
    expect(orderedCompetitions(event).map(roleLabel)).toEqual(['Série A', 'Série B', 'Final']);
  });
});
