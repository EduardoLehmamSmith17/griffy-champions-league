import { z } from 'zod';
import { tieBreakerSchema } from './seasons';

/**
 * Public fixtures/results (matches.json) and standings (standings.json). Mirror of
 * Griffy.Application.Publishing.PublicMatches / PublicStandings (C#), checked against
 * fixtures/matches.example.json and fixtures/standings.example.json.
 * Private notes and evidence (photos, links) never appear here (DP-09).
 */
export const MATCHES_SCHEMA_VERSION = 1;
export const STANDINGS_SCHEMA_VERSION = 1;

const goals = z.number().int().min(0).max(99);
const datetime = z.iso.datetime({ offset: true });

export const matchStateSchema = z.enum([
  'Scheduled',
  'Confirmed',
  'Walkover',
  'Voided',
  'DoubleDefeat',
  'Forfeit',
]);
export const resultEventTypeSchema = z.enum([
  'Confirmed',
  'Corrected',
  'Walkover',
  'Voided',
  'DoubleDefeat',
  'Forfeit',
]);

export const publicResultEventSchema = z.strictObject({
  sequence: z.number().int().min(1),
  type: resultEventTypeSchema,
  homeGoals: goals.nullable(),
  awayGoals: goals.nullable(),
  shootoutWinnerId: z.uuid().nullable(),
  publicReason: z.string().min(1).max(500).nullable(),
  recordedAt: datetime,
});

export const publicMatchSchema = z.strictObject({
  id: z.uuid(),
  seasonId: z.uuid(),
  divisionId: z.uuid(),
  stage: z.enum(['Group', 'League', 'Knockout']),
  group: z.string().min(1).max(4).nullable(),
  round: z.number().int().min(1),
  leg: z.number().int().min(1),
  deadline: z.iso.date().nullable(),
  homeId: z.uuid(),
  awayId: z.uuid(),
  state: matchStateSchema,
  homeGoals: goals.nullable(),
  awayGoals: goals.nullable(),
  shootoutWinnerId: z.uuid().nullable(),
  walkoverWinnerId: z.uuid().nullable(),
  tieId: z.string().min(1).max(12).nullable(),
  roundName: z.string().min(1).max(40).nullable(),
  history: z.array(publicResultEventSchema),
  /** D16: kick-off time. Absent while the organizer has not set it (MVP 1 data never has it). */
  scheduledAt: datetime.optional(),
});

export const publicMatchesSchema = z.strictObject({
  schemaVersion: z.literal(MATCHES_SCHEMA_VERSION),
  generatedAt: datetime,
  matches: z.array(publicMatchSchema),
});

export const publicStandingRowSchema = z.strictObject({
  position: z.number().int().min(1),
  participantId: z.uuid(),
  played: z.number().int().min(0),
  wins: z.number().int().min(0),
  draws: z.number().int().min(0),
  losses: z.number().int().min(0),
  goalsFor: z.number().int().min(0),
  goalsAgainst: z.number().int().min(0),
  goalDifference: z.number().int(),
  points: z.number().int(),
  decidedBy: tieBreakerSchema.nullable(),
  unresolvedTie: z.boolean(),
  penaltyPoints: z.number().int().min(0),
});

export const publicStandingsSchema = z.strictObject({
  schemaVersion: z.literal(STANDINGS_SCHEMA_VERSION),
  generatedAt: datetime,
  tables: z.array(
    z.strictObject({
      seasonId: z.uuid(),
      divisionId: z.uuid(),
      group: z.string().min(1).max(4).nullable(),
      rows: z.array(publicStandingRowSchema),
    }),
  ),
  penalties: z.array(
    z.strictObject({
      seasonId: z.uuid(),
      divisionId: z.uuid(),
      participantId: z.uuid(),
      matchId: z.uuid().nullable(),
      points: z.number().int().min(1),
      publicReason: z.string().min(1).max(500),
      createdAt: datetime,
    }),
  ),
});

export type PublicMatch = z.infer<typeof publicMatchSchema>;
export type PublicMatches = z.infer<typeof publicMatchesSchema>;
export type PublicResultEvent = z.infer<typeof publicResultEventSchema>;
export type PublicStandings = z.infer<typeof publicStandingsSchema>;
export type PublicStandingTable = PublicStandings['tables'][number];
export type MatchState = z.infer<typeof matchStateSchema>;
export type ResultEventType = z.infer<typeof resultEventTypeSchema>;

export function parseMatches(data: unknown): PublicMatches {
  return publicMatchesSchema.parse(data);
}

export function parseStandings(data: unknown): PublicStandings {
  return publicStandingsSchema.parse(data);
}

/** Labels shared by admin and public site. */
export const matchStateLabels: Record<MatchState, string> = {
  Scheduled: 'A jogar',
  Confirmed: 'Encerrado',
  Walkover: 'WO',
  Voided: 'Anulado',
  DoubleDefeat: 'Derrota dupla',
  Forfeit: 'Derrota por punição (1 x 0)',
};

export const resultEventLabels: Record<ResultEventType, string> = {
  Confirmed: 'Resultado lançado',
  Corrected: 'Resultado corrigido',
  Walkover: 'WO aplicado',
  Voided: 'Partida anulada',
  DoubleDefeat: 'Derrota dupla (resultado combinado)',
  Forfeit: 'Derrota por punição (anti-jogo ou 4ª queda)',
};

/** "2 x 1" or "1 x 1 (pên.)" — shootouts are never goals (DP-08). */
export function formatScore(
  match: Pick<PublicMatch, 'homeGoals' | 'awayGoals' | 'shootoutWinnerId' | 'homeId'> & { state?: string },
): string {
  // Fixed result: both players lose 0 x 3 (decided on 30/11/2026).
  if (match.state === 'DoubleDefeat') return 'Derrota dupla';
  if (match.homeGoals == null || match.awayGoals == null) return '–';
  const base = `${String(match.homeGoals)} x ${String(match.awayGoals)}`;
  if (!match.shootoutWinnerId) return base;
  return `${base} (pên. ${match.shootoutWinnerId === match.homeId ? 'mandante' : 'visitante'})`;
}

/** Score without the shoot-out, plus the shoot-out winner on its own line (keeps narrow score columns readable). */
export function scoreParts(
  match: Pick<PublicMatch, 'homeGoals' | 'awayGoals' | 'shootoutWinnerId' | 'homeId'> & { state?: string },
): { score: string; shootout: string | null } {
  const score = formatScore({ ...match, shootoutWinnerId: null });
  if (!match.shootoutWinnerId || match.state === 'DoubleDefeat') return { score, shootout: null };
  return {
    score,
    shootout: `Pênaltis: ${match.shootoutWinnerId === match.homeId ? 'mandante' : 'visitante'}`,
  };
}

/** "Ida" / "Volta" of a two-legged knockout tie; null for single matches and league rounds. */
export function legLabel(
  match: Pick<PublicMatch, 'tieId' | 'leg'>,
  all: readonly Pick<PublicMatch, 'tieId' | 'leg'>[],
): 'Ida' | 'Volta' | null {
  if (!match.tieId) return null;
  if (match.leg > 1) return 'Volta';
  return all.some((m) => m.tieId === match.tieId && m.leg > 1) ? 'Ida' : null;
}

/**
 * Sections used by both calendars: first-stage rounds ("Rodada 1"...) then knockout rounds by name ("Semifinal",
 * "Final", "Disputa de 3º lugar"), in playing order.
 */
export function matchSections<T extends { stage: string; round: number; roundName?: string | null }>(
  matches: readonly T[],
): { key: string; title: string; knockout: boolean; matches: T[] }[] {
  const sections = new Map<
    string,
    { key: string; title: string; knockout: boolean; order: number; matches: T[] }
  >();
  for (const m of matches) {
    const knockout = m.stage === 'Knockout';
    const title = knockout ? (m.roundName ?? 'Mata-mata') : `Rodada ${String(m.round)}`;
    const key = `${knockout ? 'k' : 'r'}-${title}`;
    const order = (knockout ? 10_000 : 0) + m.round * 10 + (title.startsWith('Disputa') ? 1 : 0);
    const section = sections.get(key) ?? { key, title, knockout, order, matches: [] };
    section.order = Math.min(section.order, order);
    section.matches.push(m);
    sections.set(key, section);
  }
  return [...sections.values()]
    .sort((a, b) => a.order - b.order)
    .map((s) => ({ key: s.key, title: s.title, knockout: s.knockout, matches: s.matches }));
}

/**
 * DP-28: with an odd number of players, one player per group rests in each first-stage round. Derived from the
 * fixtures: everyone who plays in the group's first stage and has no match in that round.
 */
export function restingInRound<
  T extends { stage: string; round: number; group: string | null; homeId: string; awayId: string },
>(allMatches: readonly T[], round: number): string[] {
  const groups = new Map<string, { all: Set<string>; playing: Set<string> }>();
  for (const m of allMatches) {
    if (m.stage === 'Knockout') continue;
    const key = m.group ?? '';
    const entry = groups.get(key) ?? { all: new Set<string>(), playing: new Set<string>() };
    entry.all.add(m.homeId).add(m.awayId);
    if (m.round === round) entry.playing.add(m.homeId).add(m.awayId);
    groups.set(key, entry);
  }
  return [...groups.values()].flatMap((g) => [...g.all].filter((id) => !g.playing.has(id)));
}
