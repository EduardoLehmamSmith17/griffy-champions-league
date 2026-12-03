import { z } from 'zod';

/**
 * D20/D25 events (events.json). Mirror of Griffy.Application.Publishing.PublicEvents (C#); both sides are checked
 * against fixtures/events.example.json. Published only when the "events" feature flag is on (ADR-010).
 */
export const EVENTS_SCHEMA_VERSION = 1;

export const eventKindSchema = z.enum([
  'Standalone',
  'ParallelIndependent',
  'ParallelWithFinal',
  'Divisions',
  'MixedModality',
]);
export const competitionRoleSchema = z.enum(['Main', 'Parallel', 'Division', 'Final']);
export type EventKind = z.infer<typeof eventKindSchema>;
export type CompetitionRole = z.infer<typeof competitionRoleSchema>;

export const publicEventSchema = z.strictObject({
  id: z.uuid(),
  name: z.string().min(2).max(80),
  description: z.string().max(2000).nullable(),
  kind: eventKindSchema,
  competitions: z
    .array(z.strictObject({ seasonId: z.uuid(), role: competitionRoleSchema }))
    .min(1)
    .max(64),
});

export const publicEventsSchema = z.strictObject({
  schemaVersion: z.literal(EVENTS_SCHEMA_VERSION),
  generatedAt: z.iso.datetime({ offset: true }),
  events: z.array(publicEventSchema),
});

export type PublicEvent = z.infer<typeof publicEventSchema>;
export type PublicEvents = z.infer<typeof publicEventsSchema>;

export function parseEvents(data: unknown): PublicEvents {
  return publicEventsSchema.parse(data);
}

/** Portuguese label of each event kind (admin and site). */
export const eventKindLabels: Record<EventKind, string> = {
  Standalone: 'Avulso',
  ParallelIndependent: 'Paralelo independente',
  ParallelWithFinal: 'Paralelo com final',
  Divisions: 'Divisões',
  MixedModality: 'Misto por modalidade',
};

export const competitionRoleLabels: Record<CompetitionRole, string> = {
  Main: 'Principal',
  Parallel: 'Paralela',
  Division: 'Divisão',
  Final: 'Final',
};
