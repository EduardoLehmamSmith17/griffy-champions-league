import { z } from 'zod';
import { drawResultSchema } from './draw';

/**
 * Public transparency (transparency.json): official draws only. Mirror of
 * Griffy.Application.Publishing.PublicTransparency (C#), checked against fixtures/transparency.example.json.
 * Seed and result only appear after confirmation; cancelled draws keep their public reason.
 */
export const TRANSPARENCY_SCHEMA_VERSION = 1;

const hex64 = z.string().regex(/^[a-f0-9]{64}$/);

export const publicDrawSchema = z.strictObject({
  id: z.uuid(),
  seasonId: z.uuid(),
  season: z.string().min(1).max(140),
  division: z.string().min(1).max(40),
  status: z.enum(['Committed', 'Confirmed', 'Cancelled', 'Superseded']),
  algorithm: z.string().min(1).max(40),
  createdAt: z.iso.datetime({ offset: true }),
  inputsCanonical: z.string().min(2),
  inputsHash: hex64,
  commitment: hex64,
  confirmedAt: z.iso.datetime({ offset: true }).nullable(),
  seed: hex64.nullable(),
  result: drawResultSchema.nullable(),
  cancelledAt: z.iso.datetime({ offset: true }).nullable(),
  cancelReason: z.string().min(1).max(500).nullable(),
});

export const publicTransparencySchema = z.strictObject({
  schemaVersion: z.literal(TRANSPARENCY_SCHEMA_VERSION),
  generatedAt: z.iso.datetime({ offset: true }),
  draws: z.array(publicDrawSchema),
});

export type PublicDraw = z.infer<typeof publicDrawSchema>;
export type PublicTransparency = z.infer<typeof publicTransparencySchema>;

export function parseTransparency(data: unknown): PublicTransparency {
  return publicTransparencySchema.parse(data);
}

export const drawStatusLabels: Record<PublicDraw['status'], string> = {
  Committed: 'Compromisso publicado — aguardando o sorteio',
  Confirmed: 'Confirmado — semente revelada',
  Cancelled: 'Cancelado antes da confirmação',
  Superseded: 'Substituído pelo organizador antes de qualquer resultado',
};
