import { z } from 'zod';

/**
 * Public manifest (root of the public site data).
 * Mirror of Griffy.Application.Publishing.PublicManifest (C#). Both sides are checked against
 * fixtures/manifest.example.json, so any change must update the C# record, this schema and the fixture.
 */
export const MANIFEST_SCHEMA_VERSION = 1;

export const publicFileRefSchema = z.strictObject({
  path: z.string().min(1),
  sha256: z.string().regex(/^[a-f0-9]{64}$/),
});

export const publicManifestSchema = z.strictObject({
  schemaVersion: z.literal(MANIFEST_SCHEMA_VERSION),
  generatedAt: z.iso.datetime({ offset: true }),
  league: z.strictObject({
    name: z.string().min(1).max(120),
    tagline: z.string().min(1).max(140).nullable(),
  }),
  currentSeason: z.string().min(1).nullable(),
  files: z.record(z.string(), publicFileRefSchema),
});

export type PublicManifest = z.infer<typeof publicManifestSchema>;

export function parseManifest(data: unknown): PublicManifest {
  return publicManifestSchema.parse(data);
}
