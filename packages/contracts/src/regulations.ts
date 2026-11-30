import { z } from 'zod';

/**
 * Public regulations (regulations.json, PROMPT 09). Mirror of Griffy.Application.Publishing.PublicRegulations (C#),
 * checked against fixtures/regulations.example.json. Markdown with the engine parameters already filled in; the
 * site sanitizes it (DOMPurify, closed list of tags) before display.
 */
export const REGULATIONS_SCHEMA_VERSION = 1;

const datetime = z.iso.datetime({ offset: true });

export const publicRegulationsSchema = z.strictObject({
  schemaVersion: z.literal(REGULATIONS_SCHEMA_VERSION),
  generatedAt: datetime,
  regulations: z.array(
    z.strictObject({
      seasonId: z.uuid(),
      version: z.number().int().min(0),
      isDefault: z.boolean(),
      frozenAt: datetime.nullable(),
      markdown: z.string().min(1).max(60_000),
      history: z.array(
        z.strictObject({
          number: z.number().int().min(1),
          createdAt: datetime,
          frozenAt: datetime.nullable(),
          publicReason: z.string().max(500).nullable(),
        }),
      ),
    }),
  ),
});

export type PublicRegulations = z.infer<typeof publicRegulationsSchema>;
export type PublicRegulation = PublicRegulations['regulations'][number];

export function parseRegulations(data: unknown): PublicRegulations {
  return publicRegulationsSchema.parse(data);
}

/** Tags allowed when rendering the regulation (everything else is removed by DOMPurify). */
export const regulationAllowedTags = [
  'h1',
  'h2',
  'h3',
  'h4',
  'p',
  'ul',
  'ol',
  'li',
  'strong',
  'em',
  'blockquote',
  'hr',
  'br',
  'code',
  'a',
];
